#!/usr/bin/env python3
"""Builds a Chinese-localised Immich geodata folder from the original GeoNames sources.

Immich's reverse geocoding reads these files from /build/geodata (see server/src/repositories/
map.repository.ts in immich-app/immich):
  cities500.txt, admin1CodesASCII.txt, admin2Codes.txt, countryInfo.txt,
  ne_10m_admin_0_countries.geojson, geodata-date.txt

Translation philosophy (the same as the QuickLook plugin):
  * Mainland China: official full administrative names from the GeoNames CN dump ADM2/ADM3/ADM4
    rows (e.g. 洛阳市 / 洛龙区 / 瀍河回族区, ethnic autonomous names preserved).
  * Hong Kong / Macao / Taiwan: grouped under 中国 with the mainland official naming
    (香港特别行政区 / 澳门特别行政区 / 台湾省).
  * All other countries: only the country name and admin1 (state / province / region) name are
    Chinese (from GeoNames alternateNamesV2); city and suburb names intentionally stay English,
    because literal translations often differ from what locals, tourists and the Chinese-language
    internet actually call them (e.g. Auckland City, Mission Bay).
  * The original cities500 point set is kept unchanged (no rows added or removed, so Immich's
    nearest-point boundaries do not move).

Files produced in the geodata folder:
  * cities500.txt          CN / HK / MO / TW rows localised as above; other rows unchanged
  * admin1CodesASCII.txt   all admin1 names localised to Chinese where a GeoNames Chinese name exists
  * admin2Codes.txt        admin2 names localised to Chinese where a GeoNames Chinese name exists
  * countryInfo.txt        Country column localised to Chinese for all countries (CN/HK/MO/TW = 中国)
  * ne_10m_admin_0_countries.geojson, geodata-date.txt, README.txt
Also writes an optional i18n-iso-countries compatibility pack (for older Immich versions that read
node-i18n-iso-countries langs/en.json) with Chinese country names.

Data sources: GeoNames dumps (CC BY 4.0) and Natural Earth (public domain).
Requires: numpy, shapely, opencc-python-reimplemented, pypinyin (same as build_geo_data.py).

Usage:
  python3 tools/geonames/build_immich_geodata.py --src /tmp/geodata --download
  -> writes artifacts/immich-geodata-zh/ and artifacts/immich-geodata-zh.zip
"""

import argparse
import datetime
import io
import json
import os
import shutil
import sys
import urllib.request
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_geo_data as bg  # noqa: E402

GEONAMES_DUMP = "https://download.geonames.org/export/dump/"
NE10M_URL = ("https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/"
             "geojson/ne_10m_admin_0_countries.geojson")
FILES = [
    ("cities500.zip", GEONAMES_DUMP + "cities500.zip"),
    ("admin1CodesASCII.txt", GEONAMES_DUMP + "admin1CodesASCII.txt"),
    ("admin2Codes.txt", GEONAMES_DUMP + "admin2Codes.txt"),
    ("countryInfo.txt", GEONAMES_DUMP + "countryInfo.txt"),
    ("alternateNamesV2.zip", GEONAMES_DUMP + "alternateNamesV2.zip"),
    ("CN.zip", GEONAMES_DUMP + "CN.zip"),
    ("ne_10m_admin_0_countries.geojson", NE10M_URL),
]
CITY_ZH_COUNTRIES = {"CN", "HK", "MO", "TW"}
COUNTRY_ZH = {"CN": "中国", "HK": "中国", "MO": "中国", "TW": "中国"}
REGION_ZH = {"HK": "香港特别行政区", "MO": "澳门特别行政区", "TW": "台湾省"}


def ensure_files(src, download):
    os.makedirs(src, exist_ok=True)
    for name, url in FILES:
        path = os.path.join(src, name)
        if os.path.exists(path):
            continue
        if not download:
            sys.exit("Missing %s (use --download or place it in %s)" % (name, src))
        print("Downloading", url)
        tmp = path + ".part"
        urllib.request.urlretrieve(url, tmp)
        os.replace(tmp, path)


def build_cities500(src, out_path, cn_admins):
    adm2, adm3, adm4 = cn_admins
    changed = 0
    total = 0
    with zipfile.ZipFile(os.path.join(src, "cities500.zip")) as z:
        with z.open("cities500.txt") as raw, \
                io.TextIOWrapper(raw, encoding="utf-8") as fin, \
                open(out_path, "w", encoding="utf-8", newline="") as fout:
            for line in fin:
                cols = line.rstrip("\n").split("\t")
                if len(cols) >= 15 and cols[8] in CITY_ZH_COUNTRIES:
                    total += 1
                    iso = cols[8]
                    ascii_name = cols[2].strip() or cols[1].strip()
                    zh = None
                    if iso == "CN":
                        feature = cols[7].strip()
                        short_zh = bg.choose_chinese_name(cols[3], ascii_name, prefer_full=False)
                        full_zh = bg.choose_chinese_name(cols[3], ascii_name, prefer_full=True)
                        admin1 = cols[10].strip()
                        admin2 = cols[11].strip()
                        official = None
                        if feature in ("PPLC", "PPLA", "PPLA2"):
                            official = adm2.get((admin1, admin2))
                        elif feature == "PPLA3":
                            for key_name in (short_zh, full_zh):
                                official = official or adm3.get((admin1, admin2, key_name))
                                official = official or adm4.get((admin1, admin2, key_name))
                        else:
                            for key_name in (short_zh, full_zh):
                                official = official or adm4.get((admin1, admin2, key_name))
                                official = official or adm3.get((admin1, admin2, key_name))
                        zh = official or full_zh or short_zh
                    else:
                        zh = bg.choose_chinese_name(cols[3], ascii_name)
                    if zh:
                        cols[1] = zh
                        cols[2] = zh
                        changed += 1
                    line = "\t".join(cols) + "\n"
                fout.write(line)
    print("cities500.txt: %d / %d China-region rows localised" % (changed, total))


def collect_wanted_ids(src):
    ids = set()
    with open(os.path.join(src, "countryInfo.txt"), encoding="utf-8") as f:
        for line in f:
            if line.startswith("#") or not line.strip():
                continue
            cols = line.rstrip("\n").split("\t")
            if len(cols) > 16 and cols[16].strip():
                ids.add(cols[16].strip())
    with open(os.path.join(src, "admin1CodesASCII.txt"), encoding="utf-8") as f:
        for line in f:
            cols = line.rstrip("\n").split("\t")
            if len(cols) > 3 and cols[3].strip():
                ids.add(cols[3].strip())
    with open(os.path.join(src, "admin2Codes.txt"), encoding="utf-8") as f:
        for line in f:
            cols = line.rstrip("\n").split("\t")
            if len(cols) > 3 and cols[3].strip():
                ids.add(cols[3].strip())
    return ids


def build_admin1(src, out_path, alt_zh):
    changed = 0
    with open(os.path.join(src, "admin1CodesASCII.txt"), encoding="utf-8") as fin, \
            open(out_path, "w", encoding="utf-8", newline="") as fout:
        for line in fin:
            cols = line.rstrip("\n").split("\t")
            if len(cols) >= 2:
                key = cols[0].strip()
                iso = key.split(".", 1)[0]
                zh = None
                if iso == "CN":
                    zh = bg.CN_ADMIN1_ZH.get(key)
                elif iso in REGION_ZH:
                    zh = REGION_ZH[iso]
                elif len(cols) > 3:
                    zh = alt_zh.get(cols[3].strip())
                if zh:
                    cols[1] = zh
                    cols[2] = zh
                    changed += 1
                line = "\t".join(cols) + "\n"
            fout.write(line)
    print("admin1CodesASCII.txt: %d rows localised" % changed)


def build_admin2(src, out_path, alt_zh):
    changed = 0
    with open(os.path.join(src, "admin2Codes.txt"), encoding="utf-8") as fin, \
            open(out_path, "w", encoding="utf-8", newline="") as fout:
        for line in fin:
            cols = line.rstrip("\n").split("\t")
            if len(cols) > 3:
                zh = alt_zh.get(cols[3].strip())
                if zh:
                    cols[1] = zh
                    cols[2] = zh
                    changed += 1
                    line = "\t".join(cols) + "\n"
            fout.write(line)
    print("admin2Codes.txt: %d rows localised" % changed)


def build_country_info(src, out_path, country_zh):
    changed = 0
    with open(os.path.join(src, "countryInfo.txt"), encoding="utf-8") as fin, \
            open(out_path, "w", encoding="utf-8", newline="") as fout:
        for line in fin:
            if not line.startswith("#") and line.strip():
                cols = line.rstrip("\n").split("\t")
                if cols and cols[0] in country_zh:
                    zh = country_zh[cols[0]]
                    if zh:
                        cols[4] = zh
                        changed += 1
                        line = "\t".join(cols) + "\n"
            fout.write(line)
    print("countryInfo.txt: %d countries localised" % changed)


def build_i18n_pack(out_dir, country_zh):
    """Compatibility pack for older Immich versions reading i18n-iso-countries langs/en.json."""
    langs_dir = os.path.join(out_dir, "i18n-iso-countries", "langs")
    os.makedirs(langs_dir, exist_ok=True)
    countries = {iso: name for iso, name in sorted(country_zh.items())
                 if name and iso not in ("AN", "CS")}
    path = os.path.join(langs_dir, "en.json")
    with open(path, "w", encoding="utf-8") as f:
        json.dump({"locale": "en", "countries": countries}, f, ensure_ascii=False, indent=2)
    zip_path = out_dir.rstrip("/\\") + ".zip"
    if os.path.exists(zip_path):
        os.remove(zip_path)
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        z.write(path, arcname="i18n-iso-countries/langs/en.json")
    print("wrote %s and %s (%d countries)" % (out_dir, zip_path, len(countries)))


def main():
    repo_root = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--src", default="/tmp/geodata",
                        help="directory containing the GeoNames / Natural Earth downloads")
    parser.add_argument("--out", default=os.path.join(repo_root, "artifacts", "immich-geodata-zh"),
                        help="output geodata folder")
    parser.add_argument("--download", action="store_true",
                        help="download missing source files into --src")
    parser.add_argument("--i18n-out", default=os.path.join(repo_root, "artifacts", "immich-i18n-iso-countries-zh"),
                        help="output folder for the optional i18n-iso-countries compatibility pack")
    parser.add_argument("--skip-i18n", action="store_true", help="do not build the i18n-iso-countries pack")
    args = parser.parse_args()

    ensure_files(args.src, args.download)
    os.makedirs(args.out, exist_ok=True)
    alt_zh = bg.load_alternate_zh(args.src, collect_wanted_ids(args.src))

    # Country names: CN / HK / MO / TW -> 中国; all other countries from GeoNames alternate names.
    country_zh = {}
    with open(os.path.join(args.src, "countryInfo.txt"), encoding="utf-8") as f:
        for line in f:
            if line.startswith("#") or not line.strip():
                continue
            cols = line.rstrip("\n").split("\t")
            iso = cols[0].strip()
            gid = cols[16].strip() if len(cols) > 16 else ""
            if iso in COUNTRY_ZH:
                country_zh[iso] = COUNTRY_ZH[iso]
            else:
                country_zh[iso] = alt_zh.get(gid)

    cn_admins = bg.load_cn_admin_names(args.src)
    build_cities500(args.src, os.path.join(args.out, "cities500.txt"), cn_admins)
    build_admin1(args.src, os.path.join(args.out, "admin1CodesASCII.txt"), alt_zh)
    build_admin2(args.src, os.path.join(args.out, "admin2Codes.txt"), alt_zh)
    build_country_info(args.src, os.path.join(args.out, "countryInfo.txt"), country_zh)
    shutil.copyfile(os.path.join(args.src, "ne_10m_admin_0_countries.geojson"),
                    os.path.join(args.out, "ne_10m_admin_0_countries.geojson"))
    now = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%S+00:00")
    with open(os.path.join(args.out, "geodata-date.txt"), "w", encoding="utf-8") as f:
        f.write(now + "\n")
    with open(os.path.join(args.out, "README.txt"), "w", encoding="utf-8") as f:
        f.write(
            "Immich geodata with Chinese names.\n"
            "Mainland China: official full administrative names (e.g. \u6d1b\u9633\u5e02 / \u6d1b\u9f99\u533a / \u6f4d\u6cb3\u56de\u65cf\u533a).\n"
            "Hong Kong / Macao / Taiwan: under \u4e2d\u56fd with the mainland official naming.\n"
            "Other countries: only country and admin1 region names are Chinese; city and suburb names\n"
            "stay English on purpose (literal translations often differ from how people actually call them).\n"
            "Generated from original GeoNames dumps (CC BY 4.0) and Natural Earth (public domain).\n"
            "Mount this folder at /build/geodata in the immich-server container, e.g.\n"
            "  - ./geodata:/build/geodata\n"
            "The original cities500 point set is unchanged; only names were localised.\n")

    zip_path = args.out.rstrip("/\\") + ".zip"
    if os.path.exists(zip_path):
        os.remove(zip_path)
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        for name in sorted(os.listdir(args.out)):
            path = os.path.join(args.out, name)
            if os.path.isfile(path):
                z.write(path, arcname=name)
    print("wrote %s and %s" % (args.out, zip_path))
    if not args.skip_i18n:
        build_i18n_pack(args.i18n_out, country_zh)


if __name__ == "__main__":
    main()
