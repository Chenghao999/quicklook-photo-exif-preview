#!/usr/bin/env python3
"""Builds a Chinese-localised Immich geodata folder from the original GeoNames sources.

Immich's reverse geocoding reads these files from /build/geodata (see server/src/repositories/
map.repository.ts in immich-app/immich):
  cities500.txt, admin1CodesASCII.txt, admin2Codes.txt, countryInfo.txt,
  ne_10m_admin_0_countries.geojson, geodata-date.txt

This script keeps the original point set (no rows added or removed, so Immich's nearest-point
boundaries do not move) and replaces names for China and the Chinese-named regions Hong Kong,
Macao and Taiwan:
  * cities500.txt          name / asciiname -> Simplified Chinese names from the embedded
                           alternatenames column; mainland China rows use the official full names
                           from the GeoNames CN dump ADM2/ADM3/ADM4 data (e.g. 洛阳市 / 洛龙区 /
                           瀍河回族区), Hong Kong / Macao / Taiwan rows use the cities500 aliases
  * admin1CodesASCII.txt   Chinese province names for CN; Hong Kong / Macao / Taiwan rows ->
                           香港特别行政区 / 澳门特别行政区 / 台湾省
  * countryInfo.txt        Country column for CN / HK / MO / TW -> 中国
  * admin2Codes.txt and ne_10m_admin_0_countries.geojson are copied unchanged.

Data sources: GeoNames dumps (CC BY 4.0) and Natural Earth (public domain).
Requires: numpy, shapely, opencc-python-reimplemented, pypinyin (same as build_geo_data.py).

Usage:
  python3 tools/geonames/build_immich_geodata.py --src /tmp/geodata --download
  -> writes artifacts/immich-geodata-zh/ and artifacts/immich-geodata-zh.zip
"""

import argparse
import datetime
import io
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


def build_admin1(src, out_path):
    changed = 0
    with open(os.path.join(src, "admin1CodesASCII.txt"), encoding="utf-8") as fin, \
            open(out_path, "w", encoding="utf-8", newline="") as fout:
        for line in fin:
            cols = line.rstrip("\n").split("\t")
            if len(cols) >= 2:
                key = cols[0].strip()
                iso = key.split(".", 1)[0]
                if iso == "CN" and key in bg.CN_ADMIN1_ZH:
                    zh = bg.CN_ADMIN1_ZH[key]
                    cols[1] = zh
                    cols[2] = zh
                    changed += 1
                elif iso in REGION_ZH:
                    zh = REGION_ZH[iso]
                    cols[1] = zh
                    cols[2] = zh
                    changed += 1
                line = "\t".join(cols) + "\n"
            fout.write(line)
    print("admin1CodesASCII.txt: %d rows localised" % changed)


def build_country_info(src, out_path):
    changed = 0
    with open(os.path.join(src, "countryInfo.txt"), encoding="utf-8") as fin, \
            open(out_path, "w", encoding="utf-8", newline="") as fout:
        for line in fin:
            if not line.startswith("#") and line.strip():
                cols = line.rstrip("\n").split("\t")
                if cols and cols[0] in COUNTRY_ZH:
                    cols[4] = COUNTRY_ZH[cols[0]]
                    changed += 1
                    line = "\t".join(cols) + "\n"
            fout.write(line)
    print("countryInfo.txt: %d countries mapped to 中国" % changed)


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
    args = parser.parse_args()

    ensure_files(args.src, args.download)
    os.makedirs(args.out, exist_ok=True)
    cn_admins = bg.load_cn_admin_names(args.src)
    build_cities500(args.src, os.path.join(args.out, "cities500.txt"), cn_admins)
    build_admin1(args.src, os.path.join(args.out, "admin1CodesASCII.txt"))
    build_country_info(args.src, os.path.join(args.out, "countryInfo.txt"))
    shutil.copyfile(os.path.join(args.src, "admin2Codes.txt"),
                    os.path.join(args.out, "admin2Codes.txt"))
    shutil.copyfile(os.path.join(args.src, "ne_10m_admin_0_countries.geojson"),
                    os.path.join(args.out, "ne_10m_admin_0_countries.geojson"))
    now = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%S+00:00")
    with open(os.path.join(args.out, "geodata-date.txt"), "w", encoding="utf-8") as f:
        f.write(now + "\n")
    with open(os.path.join(args.out, "README.txt"), "w", encoding="utf-8") as f:
        f.write(
            "Immich geodata for Chinese place names (China, Hong Kong, Macao, Taiwan).\n"
            "Generated from original GeoNames dumps (CC BY 4.0) and Natural Earth (public domain).\n"
            "Mount this folder at /build/geodata in the immich-server container, e.g.\n"
            "  - ./geodata:/build/geodata\n"
            "Keep the original cities500 point set; only names were localised.\n")

    zip_path = args.out.rstrip("/\\") + ".zip"
    if os.path.exists(zip_path):
        os.remove(zip_path)
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        for name in sorted(os.listdir(args.out)):
            path = os.path.join(args.out, name)
            if os.path.isfile(path):
                z.write(path, arcname=name)
    print("wrote %s and %s" % (args.out, zip_path))


if __name__ == "__main__":
    main()
