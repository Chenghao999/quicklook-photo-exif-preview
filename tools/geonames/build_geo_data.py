#!/usr/bin/env python3
"""Builds the offline reverse-geocoding dataset embedded in PhotoExifPreview.Core.

Data sources (English names, plus Simplified / Traditional Chinese names for countries, admin1
regions, and cities / suburbs in China, Hong Kong, Macao and Taiwan):
  * GeoNames dump files (https://download.geonames.org/export/dump/), CC BY 4.0:
      - cities500.zip          populated places with population > 500 (cities500.txt); the
                               embedded alternate-name column supplies Chinese city / suburb names
      - admin1CodesASCII.txt   admin1 (state / province / region) names
      - countryInfo.txt        ISO country code -> English country name
      - alternateNamesV2.zip   Chinese country and admin1 names (matched by geonameid)
      - CN.zip                 GeoNames China full dump; its ADM2/ADM3/ADM4 rows supply the
                               official full Chinese district / county / street names (including
                               ethnic autonomous names, e.g. 洛阳市 / 洛龙区 / 瀍河回族区)
  * Natural Earth 1:50m Admin 0 countries GeoJSON (public domain), used only for the
    rasterized country fallback when no city is within 25 km:
      https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_50m_admin_0_countries.geojson

Output: src/PhotoExifPreview.Core/Geo/geo-data.bin.gz.part00..NN (1 MB parts of the gzip-compressed
binary, little-endian, concatenated by PhotoExifPreview.Core/GeoGeocoder.cs).

Binary layout (before gzip):
  magic "QGEO", u8 version (3), u8 reserved, u16 countryCount
    countries: u16 nameLen, utf8 bytes, u16 zhHansLen, utf8 bytes, u16 zhHantLen, utf8 bytes
  u16 regionCount
    regions: u16 nameLen, utf8 bytes, u16 zhHansLen, utf8 bytes, u16 zhHantLen, utf8 bytes,
    u16 countryIndex
  u32 cityCount
    cities sorted by latE5 ascending: i32 latE5, i32 lonE5, u16 countryIndex,
    u16 regionIndex (0xFFFF = none), u32 population, u8 featureCode,
    u32 nameOffset, u16 nameLen, u32 zhHansOffset, u16 zhHansLen,
    u32 zhHantOffset, u16 zhHantLen
  (empty Chinese strings are written as length 0; only China + HK / MO / TW carry them)
  u32 namePoolLen, utf8 bytes (city names, concatenated)
  u16 gridW, u16 gridH
    grid: gridW*gridH bytes, cell = countryIndex or 255 (none); row 0 is the northernmost
    row (cell centres at lat = 90 - (row + 0.5) * 0.25, lon = -180 + (col + 0.5) * 0.25).

Requires Python 3.9+ with numpy, shapely, opencc-python-reimplemented and pypinyin:
  python3 -m pip install numpy shapely opencc-python-reimplemented pypinyin

Usage:
  python3 tools/geonames/build_geo_data.py --src /tmp/geodata
  python3 tools/geonames/build_geo_data.py --src /tmp/geodata --download
"""

import argparse
import gzip
import io
import json
import os
import re
import struct
import sys
import urllib.request
import zipfile

import numpy as np
import shapely
from opencc import OpenCC
from pypinyin import lazy_pinyin
from shapely.geometry import shape

GEONAMES_DUMP = "https://download.geonames.org/export/dump/"
NE_COUNTRIES_URL = (
    "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/"
    "geojson/ne_50m_admin_0_countries.geojson"
)
FILES = [
    ("cities500.zip", GEONAMES_DUMP + "cities500.zip"),
    ("admin1CodesASCII.txt", GEONAMES_DUMP + "admin1CodesASCII.txt"),
    ("countryInfo.txt", GEONAMES_DUMP + "countryInfo.txt"),
    ("alternateNamesV2.zip", GEONAMES_DUMP + "alternateNamesV2.zip"),
    ("CN.zip", GEONAMES_DUMP + "CN.zip"),
    ("ne_50m_admin_0_countries.geojson", NE_COUNTRIES_URL),
]

GRID_STEP = 0.25  # degrees
GRID_W = int(round(360.0 / GRID_STEP))  # 1440
GRID_H = int(round(180.0 / GRID_STEP))  # 720
NONE = 255

# Chinese names are generated only for China and the Chinese-named regions Hong Kong, Macao and
# Taiwan. Country / region names follow the mainland official naming: Taiwan is 台湾省, Hong Kong
# is 香港特别行政区 and Macao is 澳门特别行政区, all under the country 中国.
COUNTRY_ZH = {
    "CN": ("中国", "中國"),
    "HK": ("中国", "中國"),
    "MO": ("中国", "中國"),
    "TW": ("中国", "中國"),
}

# Mainland province-level official names (Simplified; Traditional is derived with OpenCC).
CN_ADMIN1_ZH = {
    "CN.01": "安徽省",
    "CN.02": "浙江省",
    "CN.03": "江西省",
    "CN.04": "江苏省",
    "CN.05": "吉林省",
    "CN.06": "青海省",
    "CN.07": "福建省",
    "CN.08": "黑龙江省",
    "CN.09": "河南省",
    "CN.10": "河北省",
    "CN.11": "湖南省",
    "CN.12": "湖北省",
    "CN.13": "新疆维吾尔自治区",
    "CN.14": "西藏自治区",
    "CN.15": "甘肃省",
    "CN.16": "广西壮族自治区",
    "CN.18": "贵州省",
    "CN.19": "辽宁省",
    "CN.20": "内蒙古自治区",
    "CN.21": "宁夏回族自治区",
    "CN.22": "北京市",
    "CN.23": "上海市",
    "CN.24": "山西省",
    "CN.25": "山东省",
    "CN.26": "陕西省",
    "CN.28": "天津市",
    "CN.29": "云南省",
    "CN.30": "广东省",
    "CN.31": "海南省",
    "CN.32": "四川省",
    "CN.33": "重庆市",
}

REGION_ZH = {
    "HK": ("香港特别行政区", "香港特別行政區"),
    "MO": ("澳门特别行政区", "澳門特別行政區"),
    "TW": ("台湾省", "台灣省"),
}
REGION_EN = {
    "HK": "Hong Kong",
    "MO": "Macao",
    "TW": "Taiwan",
}

CITY_ZH_COUNTRIES = {"CN", "HK", "MO", "TW"}

_CONVERTER_T2S = OpenCC("t2s")
_CONVERTER_S2T = OpenCC("s2t")
_CJK_NAME_RE = re.compile(r"^[\u4e00-\u9fff·]+$")
_ASCII_KEY_RE = re.compile(r"[^a-z0-9]")


def to_traditional(text):
    return _CONVERTER_S2T.convert(text)


def choose_chinese_name(alternate_names, ascii_name, prefer_full=False):
    """Picks a Chinese place name from the cities alternatenames column.

    Candidates are converted to Simplified Chinese first; the one whose pinyin matches the
    English/ascii name wins (e.g. Shenzhen -> 深圳 rather than the historical 宝安). When no
    pinyin match exists the shortest candidate is used (e.g. Hong Kong -> 香港). With
    prefer_full=True candidates carrying an administrative suffix (市 / 区 / 县 / 街道 …) are
    preferred, e.g. 洛阳市 instead of 洛阳 and 米市巷街道 instead of 米市巷."""
    candidates = []
    for raw in alternate_names.split(","):
        name = raw.strip()
        if not name or len(name) > 24 or not _CJK_NAME_RE.match(name):
            continue
        simplified = _CONVERTER_T2S.convert(name)
        if simplified not in candidates:
            candidates.append(simplified)
    if not candidates:
        return None
    pool = candidates
    if prefer_full:
        suffixed = [name for name in candidates if name.endswith(ADMIN_SUFFIXES)]
        if suffixed:
            pool = suffixed
    key = _ASCII_KEY_RE.sub("", ascii_name.lower())
    if key:
        matched = []
        for name in pool:
            pinyin = _ASCII_KEY_RE.sub("", "".join(lazy_pinyin(name)).lower())
            if pinyin == key:
                matched.append(name)
        if matched:
            return min(matched, key=len)
    return min(pool, key=len)

# cities500 feature codes (column 8) mapped to the 1-byte ids read by GeoGeocoder.cs.
FEATURE_CODE_IDS = {
    "PPL": 1,
    "PPLA": 2,
    "PPLA2": 3,
    "PPLA3": 4,
    "PPLA4": 5,
    "PPLA5": 6,
    "PPLC": 7,
    "PPLF": 8,
    "PPLG": 9,
    "PPLH": 10,
    "PPLX": 11,
    "PPLL": 12,
    "PPLQ": 13,
    "PPLR": 14,
    "PPLS": 15,
    "PPLW": 16,
    "PPLCH": 17,
    "STLMT": 18,
}


ADMIN_SUFFIXES = (
    "省", "市", "区", "县", "旗", "盟", "镇", "乡", "街道",
    "自治区", "自治州", "自治县", "自治旗", "林区", "特区", "矿区", "地区",
)


def load_cn_admin_names(src):
    """Official full Chinese names for Chinese administrative divisions from GeoNames CN.txt.

    Returns (adm2, adm3, adm4):
      adm2: (admin1, admin2) -> full official name (e.g. 09, 4103 -> 洛阳市)
      adm3 / adm4: (admin1, admin2, any Chinese alias) -> full official name
    ADM3 / ADM4 alternate names include short names without suffixes (洛龙, 瀍河, 米市巷) and
    the full official name (洛龙区, 瀍河回族区, 米市巷街道); the latter carries the district /
    county / street suffix and ethnic autonomous designations."""
    adm2 = {}
    adm3 = {}
    adm4 = {}
    with zipfile.ZipFile(os.path.join(src, "CN.zip")) as z:
        with z.open("CN.txt") as raw:
            for line in io.TextIOWrapper(raw, encoding="utf-8"):
                cols = line.rstrip("\n").split("\t")
                if len(cols) < 15:
                    continue
                code = cols[7].strip()
                if code not in ("ADM2", "ADM3", "ADM4"):
                    continue
                admin1 = cols[10].strip()
                admin2 = cols[11].strip()
                names = []
                for raw_name in cols[3].split(","):
                    name = raw_name.strip()
                    if not name or len(name) > 24 or not _CJK_NAME_RE.match(name):
                        continue
                    simplified = _CONVERTER_T2S.convert(name)
                    if simplified not in names:
                        names.append(simplified)
                if not names:
                    continue
                full = next((n for n in names if n.endswith(ADMIN_SUFFIXES)), None)
                if code == "ADM2":
                    if full and admin1 and admin2:
                        adm2[(admin1, admin2)] = full
                    continue
                if not full:
                    continue
                target = adm3 if code == "ADM3" else adm4
                for n in names:
                    target.setdefault((admin1, admin2, n), full)
    print("China official admin names: %d prefectures, %d districts/counties, %d streets/towns" % (
        len(set(adm2.items())), len(set(adm3.values())), len(set(adm4.values()))))
    return adm2, adm3, adm4


def ensure_files(src, download):
    os.makedirs(src, exist_ok=True)
    for name, url in FILES:
        path = os.path.join(src, name)
        if os.path.exists(path):
            continue
        if not download:
            sys.exit("Missing %s (run with --download or place it in %s)" % (name, src))
        print("Downloading", url)
        tmp = path + ".part"
        urllib.request.urlretrieve(url, tmp)
        os.replace(tmp, path)


ZH_LANG_PRIORITY = {
    "zh-Hans": 0,
    "zh-CN": 1,
    "zh": 2,
    "zh-SG": 3,
    "zh-Hant": 4,
    "zh-TW": 5,
    "zh-HK": 6,
    "zh-MO": 7,
    "zh-MY": 8,
}


def load_alternate_zh(src, wanted_ids):
    """Returns geonameid -> best Simplified Chinese name from GeoNames alternateNamesV2."""
    path = os.path.join(src, "alternateNamesV2.zip")
    best = {}
    best_score = {}
    with zipfile.ZipFile(path) as z:
        with z.open("alternateNamesV2.txt") as raw:
            for line in io.TextIOWrapper(raw, encoding="utf-8"):
                parts = line.rstrip("\n").split("\t")
                if len(parts) < 8:
                    continue
                gid = parts[1]
                if gid not in wanted_ids:
                    continue
                lang = parts[2]
                if lang not in ZH_LANG_PRIORITY:
                    continue
                name = parts[3].strip()
                if not name:
                    continue
                if parts[7] == "1":  # historic
                    continue
                score = (
                    0 if parts[4] == "1" else 1,  # preferred name first
                    0 if parts[5] != "1" else 1,  # avoid short names when a full name exists
                    0 if parts[6] != "1" else 1,  # avoid colloquial names
                    ZH_LANG_PRIORITY[lang],
                    len(name),
                    name,
                )
                if gid not in best_score or score < best_score[gid]:
                    best_score[gid] = score
                    best[gid] = _CONVERTER_T2S.convert(name)
    print("Chinese alternate names matched: %d / %d ids" % (len(best), len(wanted_ids)))
    return best


def load_countries(src):
    countries = []  # (name, zhHans, zhHant, geonameId) while loading
    index = {}
    with open(os.path.join(src, "countryInfo.txt"), encoding="utf-8") as f:
        for line in f:
            if line.startswith("#") or not line.strip():
                continue
            cols = line.rstrip("\n").split("\t")
            iso, name = cols[0].strip(), cols[4].strip()
            gid = cols[16].strip() if len(cols) > 16 else ""
            if iso not in index:
                index[iso] = len(countries)
                countries.append([name, None, None, gid])
    if len(countries) > 254:
        sys.exit("Too many countries for the 1-byte grid cell (%d)" % len(countries))
    return countries, index


def load_admin1_geoname_ids(src):
    ids = set()
    with open(os.path.join(src, "admin1CodesASCII.txt"), encoding="utf-8") as f:
        for line in f:
            cols = line.rstrip("\n").split("\t")
            if len(cols) > 3:
                ids.add(cols[3].strip())
    return ids


def load_regions(src, country_index, alt_zh):
    regions = []  # (name, zhHans, zhHant, countryIndex)
    region_index = {}
    missing_cn = []
    with open(os.path.join(src, "admin1CodesASCII.txt"), encoding="utf-8") as f:
        for line in f:
            cols = line.rstrip("\n").split("\t")
            if len(cols) < 2:
                continue
            key = cols[0].strip()
            iso = key.split(".", 1)[0]
            if iso not in country_index:
                continue
            region_index[key] = len(regions)
            zh_hans = zh_hant = None
            if iso == "CN":
                zh_hans = CN_ADMIN1_ZH.get(key)
                if zh_hans is None:
                    missing_cn.append(key)
                else:
                    zh_hant = to_traditional(zh_hans)
            elif iso in REGION_ZH:
                zh_hans, zh_hant = REGION_ZH[iso]
            else:
                gid = cols[3].strip() if len(cols) > 3 else ""
                zh_hans = alt_zh.get(gid)
                if zh_hans:
                    zh_hant = to_traditional(zh_hans)
            regions.append((cols[1].strip(), zh_hans, zh_hant, country_index[iso]))
    if missing_cn:
        sys.exit("Missing Chinese admin1 names for: %s" % ", ".join(sorted(missing_cn)))
    return regions, region_index


def load_cities(src, country_index, region_index, cn_admins=None):
    adm2, adm3, adm4 = cn_admins if cn_admins else ({}, {}, {})
    cities = []
    missing_region = 0
    missing_country = 0
    with zipfile.ZipFile(os.path.join(src, "cities500.zip")) as z:
        with z.open("cities500.txt") as raw:
            for line in io.TextIOWrapper(raw, encoding="utf-8"):
                cols = line.rstrip("\n").split("\t")
                if len(cols) < 15:
                    continue
                name = cols[1].strip()
                try:
                    lat = float(cols[4])
                    lon = float(cols[5])
                except ValueError:
                    continue
                if not name or not (-90.0 <= lat <= 90.0) or not (-180.0 <= lon <= 180.0):
                    continue
                iso = cols[8].strip()
                if iso not in country_index:
                    missing_country += 1
                    continue
                key = iso + "." + cols[10].strip()
                ridx = region_index.get(key)
                if ridx is None:
                    missing_region += 1
                    ridx = 0xFFFF
                lat_e5 = int(round(lat * 100000.0))
                lon_e5 = int(round(lon * 100000.0))
                try:
                    population = max(0, int(cols[14] or 0))
                except ValueError:
                    population = 0
                feature_code = cols[7].strip()
                feature = FEATURE_CODE_IDS.get(feature_code, 0)
                zh_hans = zh_hant = None
                ascii_name = cols[2].strip() or name
                if iso == "CN":
                    short_zh = choose_chinese_name(cols[3], ascii_name, prefer_full=False)
                    full_zh = choose_chinese_name(cols[3], ascii_name, prefer_full=True)
                    if short_zh is not None or full_zh is not None:
                        admin1 = cols[10].strip()
                        admin2 = cols[11].strip()
                        official = None
                        if feature_code in ("PPLC", "PPLA", "PPLA2"):
                            official = adm2.get((admin1, admin2))
                        elif feature_code == "PPLA3":
                            for key_name in (short_zh, full_zh):
                                official = official or adm3.get((admin1, admin2, key_name))
                                official = official or adm4.get((admin1, admin2, key_name))
                        else:
                            for key_name in (short_zh, full_zh):
                                official = official or adm4.get((admin1, admin2, key_name))
                                official = official or adm3.get((admin1, admin2, key_name))
                        zh_hans = official or full_zh or short_zh
                        if zh_hans is not None:
                            zh_hant = to_traditional(zh_hans)
                elif iso in CITY_ZH_COUNTRIES:
                    zh_hans = choose_chinese_name(cols[3], ascii_name)
                    if zh_hans is not None:
                        zh_hant = to_traditional(zh_hans)
                cities.append((lat_e5, lon_e5, country_index[iso], ridx, population, feature,
                               name, zh_hans, zh_hant))
    # The C# lookup binary-searches on latE5.
    cities.sort(key=lambda c: (c[0], c[1], c[6]))
    zh_count = sum(1 for c in cities if c[7])
    print("cities: %d (missing admin1: %d, unknown country: %d, with Chinese name: %d)" % (
        len(cities), missing_region, missing_country, zh_count))
    return cities


def rasterize_countries(src, country_index, countries):
    grid = np.full(GRID_W * GRID_H, NONE, dtype=np.uint8)
    with open(os.path.join(src, "ne_50m_admin_0_countries.geojson"), encoding="utf-8") as f:
        geo = json.load(f)

    # A few Natural Earth features have no usable ISO_A2 code; map by ADM0_A3 when GeoNames has
    # the entity under another code, otherwise skip (they fall back to "no country").
    a3_map = {
        "SOL": None,      # Somaliland: no separate GeoNames country
        "CYN": None,      # Northern Cyprus
        "KAS": None,      # Siachen Glacier
        "IOA": "AU",      # Australian Indian Ocean Territories
        "ATC": "AU",      # Ashmore and Cartier Islands
    }

    assigned = 0
    for feature in geo["features"]:
        props = feature["properties"]
        iso = (props.get("ISO_A2_EH") or "").strip()
        if not iso or iso.startswith("-"):
            iso = (props.get("ISO_A2") or "").strip()
        if iso in a3_map:
            iso = a3_map[iso]
        if not iso or iso.startswith("-") or iso not in country_index:
            print("  skip country feature:", props.get("NAME"), iso, props.get("ADM0_A3"))
            continue
        cidx = country_index[iso]
        geom = shape(feature["geometry"])
        minx, miny, maxx, maxy = geom.bounds
        col0 = max(0, int(np.floor((minx + 180.0) / GRID_STEP)) - 1)
        col1 = min(GRID_W - 1, int(np.ceil((maxx + 180.0) / GRID_STEP)) + 1)
        row0 = max(0, int(np.floor((90.0 - maxy) / GRID_STEP)) - 1)
        row1 = min(GRID_H - 1, int(np.ceil((90.0 - miny) / GRID_STEP)) + 1)
        if col1 < col0 or row1 < row0:
            continue
        cols = np.arange(col0, col1 + 1)
        rows = np.arange(row0, row1 + 1)
        lons = -180.0 + (cols + 0.5) * GRID_STEP
        lats = 90.0 - (rows + 0.5) * GRID_STEP
        lon_grid, lat_grid = np.meshgrid(lons, lats)
        mask = shapely.contains_xy(geom, lon_grid, lat_grid)
        if not mask.any():
            continue
        rr, cc = np.nonzero(mask)
        grid[(rows[rr]) * GRID_W + cols[cc]] = cidx
        assigned += int(mask.sum())
    print("country grid: %dx%d, land cells assigned: %d, countries: %d" % (
        GRID_W, GRID_H, assigned, len(countries)))
    return grid


def write_dataset(out_path, countries, regions, cities, grid):
    name_pool = bytearray()

    def add_to_pool(text):
        if not text:
            return 0, 0
        raw = text.encode("utf-8")
        offset = len(name_pool)
        name_pool.extend(raw)
        return offset, len(raw)

    name_entries = []
    for lat_e5, lon_e5, cidx, ridx, population, feature, name, zh_hans, zh_hant in cities:
        en_off, en_len = add_to_pool(name)
        hans_off, hans_len = add_to_pool(zh_hans)
        hant_off, hant_len = add_to_pool(zh_hant)
        name_entries.append((lat_e5, lon_e5, cidx, ridx, population, feature,
                             en_off, en_len, hans_off, hans_len, hant_off, hant_len))

    def write_text(text):
        raw = text.encode("utf-8") if text else b""
        buf.write(struct.pack("<H", len(raw)))
        if raw:
            buf.write(raw)

    buf = io.BytesIO()
    buf.write(b"QGEO")
    buf.write(struct.pack("<BBH", 3, 0, len(countries)))
    for name, zh_hans, zh_hant in countries:
        write_text(name)
        write_text(zh_hans)
        write_text(zh_hant)
    buf.write(struct.pack("<H", len(regions)))
    for name, zh_hans, zh_hant, cidx in regions:
        write_text(name)
        write_text(zh_hans)
        write_text(zh_hant)
        buf.write(struct.pack("<H", cidx))
    buf.write(struct.pack("<I", len(cities)))
    for (lat_e5, lon_e5, cidx, ridx, population, feature,
         en_off, en_len, hans_off, hans_len, hant_off, hant_len) in name_entries:
        buf.write(struct.pack("<iiHHIBIHIHIH", lat_e5, lon_e5, cidx, ridx, population, feature,
                              en_off, en_len, hans_off, hans_len, hant_off, hant_len))
    buf.write(struct.pack("<I", len(name_pool)))
    buf.write(name_pool)
    buf.write(struct.pack("<HH", GRID_W, GRID_H))
    buf.write(grid.tobytes())

    raw_bytes = buf.getvalue()
    out_dir = os.path.dirname(out_path)
    os.makedirs(out_dir, exist_ok=True)
    # Remove previous single file / parts before writing the new dataset.
    for name in os.listdir(out_dir):
        if name.startswith(os.path.basename(out_path)):
            os.remove(os.path.join(out_dir, name))
    with gzip.GzipFile(out_path, "wb", compresslevel=9, mtime=0) as gz:
        # mtime=0 keeps the output reproducible.
        gz.write(raw_bytes)
    gz_size = os.path.getsize(out_path)
    # Split the compressed dataset into 1 MB parts so that each part can be uploaded through the
    # GitHub REST API (1 MB blob payload limit); GeoGeocoder concatenates the parts in order.
    part_size = 1000000
    part_names = []
    with open(out_path, "rb") as f:
        part_index = 0
        while True:
            chunk = f.read(part_size)
            if not chunk:
                break
            part_name = "%s.part%02d" % (out_path, part_index)
            with open(part_name, "wb") as pf:
                pf.write(chunk)
            part_names.append(part_name)
            part_index += 1
    os.remove(out_path)
    print("wrote %s: %d bytes raw -> %d bytes gzip in %d parts (%s)" % (
        out_path, len(raw_bytes), gz_size, len(part_names),
        ", ".join(os.path.basename(p) for p in part_names)))


def main():
    default_out = os.path.normpath(os.path.join(
        os.path.dirname(os.path.abspath(__file__)), "..", "..",
        "src", "PhotoExifPreview.Core", "Geo", "geo-data.bin.gz"))
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--src", default="/tmp/geodata",
                        help="directory containing the GeoNames / Natural Earth downloads")
    parser.add_argument("--out", default=default_out, help="output .bin.gz path")
    parser.add_argument("--download", action="store_true",
                        help="download missing source files into --src")
    args = parser.parse_args()

    ensure_files(args.src, args.download)
    countries, country_index = load_countries(args.src)
    wanted_ids = {c[3] for c in countries if c[3]}
    wanted_ids |= load_admin1_geoname_ids(args.src)
    alt_zh = load_alternate_zh(args.src, wanted_ids)
    for iso, idx in country_index.items():
        name, _zh_hans, _zh_hant, gid = countries[idx]
        if iso in COUNTRY_ZH:
            zh_hans, zh_hant = COUNTRY_ZH[iso]
        else:
            zh_hans = alt_zh.get(gid)
            zh_hant = to_traditional(zh_hans) if zh_hans else None
        countries[idx] = (name, zh_hans, zh_hant)
    countries = [tuple(c) for c in countries]
    regions, region_index = load_regions(args.src, country_index, alt_zh)
    cn_admins = load_cn_admin_names(args.src)
    cities = load_cities(args.src, country_index, region_index, cn_admins)
    grid = rasterize_countries(args.src, country_index, countries)
    write_dataset(args.out, countries, regions, cities, grid)


if __name__ == "__main__":
    main()
