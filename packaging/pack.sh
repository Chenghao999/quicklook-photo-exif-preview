#!/usr/bin/env bash
# Builds the QuickLook plugin in Release and assembles the .qlplugin package
# (a zip with QuickLook.Plugin.Metadata.config at its root, as expected by
# QuickLook's PluginInstaller).
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
if command -v python3 >/dev/null 2>&1; then
    PY=python3
elif command -v python >/dev/null 2>&1; then
    PY=python
else
    echo "ERROR: python3 / python is required to read the version" >&2
    exit 1
fi
VERSION="$("$PY" - "$ROOT/packaging/QuickLook.Plugin.Metadata.config" <<'PY'
import re, sys
text = open(sys.argv[1], encoding="utf-8").read()
match = re.search(r"<Version>([^<]+)</Version>", text)
print(match.group(1).strip() if match else "1.0.0")
PY
)"

PLUGIN_PROJ="$ROOT/src/QuickLook.Plugin.PhotoExifPreview/QuickLook.Plugin.PhotoExifPreview.csproj"
OUT="$ROOT/src/QuickLook.Plugin.PhotoExifPreview/bin/Release"
STAGE="$ROOT/artifacts/stage"
ART="$ROOT/artifacts"

echo "==> Building QuickLook.Plugin.PhotoExifPreview $VERSION (Release, net462)"
# Remove stale outputs first: PreserveNewest leaves older-dated native files (and removed
# dependencies) behind, which would otherwise end up in the package.
rm -rf "$OUT"
dotnet build "$PLUGIN_PROJ" -c Release -v q

rm -rf "$STAGE"
mkdir -p "$STAGE" "$ART"

# Copy everything except symbols and macOS metadata.
(cd "$OUT" && find . -type f ! -name "*.pdb" ! -name ".DS_Store" -print0 | while IFS= read -r -d '' f; do
    mkdir -p "$STAGE/$(dirname "$f")"
    cp "$f" "$STAGE/$f"
done)

cp "$ROOT/packaging/QuickLook.Plugin.Metadata.config" "$STAGE/QuickLook.Plugin.Metadata.config"
cp "$ROOT/LICENSE" "$STAGE/LICENSE"
cp "$ROOT/THIRD-PARTY-NOTICES.md" "$STAGE/THIRD-PARTY-NOTICES.md"

# Sanity checks on the staged package.
for required in \
    QuickLook.Plugin.Metadata.config \
    QuickLook.Plugin.PhotoExifPreview.dll \
    PhotoExifPreview.Core.dll \
    MetadataExtractor.dll \
    XmpCore.dll \
    System.Memory.dll \
    libheif/x64/libheif.dll \
    libheif/x64/libde265.dll \
    libheif/x64/dav1d.dll \
    libheif/x86/libheif.dll \
    libheif/x86/libde265.dll \
    libheif/x86/dav1d.dll \
    libheif/arm64/libheif.dll \
    libheif/arm64/libde265.dll \
    libheif/arm64/dav1d.dll \
    libraw23/x64/raw23_bridge.dll \
    libraw23/x86/raw23_bridge.dll \
    libraw23/arm64/raw23_bridge.dll \
    Translations.config \
    viewer/index.html \
    viewer/vendor/versions.json; do
    if [ ! -f "$STAGE/$required" ]; then
        echo "ERROR: missing $required in staged package" >&2
        exit 1
    fi
done
if ! ls "$STAGE"/Geo/geo-data.bin.gz* >/dev/null 2>&1; then
    echo "ERROR: missing Geo/geo-data.bin.gz* in staged package" >&2
    exit 1
fi
if [ -f "$STAGE/QuickLook.Common.dll" ]; then
    echo "ERROR: QuickLook.Common.dll must not be shipped (the host provides it)" >&2
    exit 1
fi

QLPLUGIN="$ART/QuickLook.Plugin.PhotoExifPreview-$VERSION.qlplugin"
ZIP="$ART/QuickLook.Plugin.PhotoExifPreview-$VERSION.zip"
rm -f "$QLPLUGIN" "$ZIP"

if command -v zip >/dev/null 2>&1; then
    (cd "$STAGE" && zip -q -r -X "$QLPLUGIN" . -x "*.DS_Store" -x "__MACOSX/*")
else
    # Windows runners (Git Bash) may not ship the zip tool: use Python's zipfile instead.
    if command -v cygpath >/dev/null 2>&1; then
        STAGE_ARG="$(cygpath -w "$STAGE")"
        OUT_ARG="$(cygpath -w "$QLPLUGIN")"
    else
        STAGE_ARG="$STAGE"
        OUT_ARG="$QLPLUGIN"
    fi
    "$PY" - "$STAGE_ARG" "$OUT_ARG" <<'PY'
import os, sys, zipfile
stage, out = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for root, dirs, files in os.walk(stage):
        dirs.sort()
        for name in sorted(files):
            if name == ".DS_Store" or name.startswith("._"):
                continue
            full = os.path.join(root, name)
            rel = os.path.relpath(full, stage).replace(os.sep, "/")
            z.write(full, rel)
PY
fi
cp "$QLPLUGIN" "$ZIP"

echo "==> Packaged:"
ls -lh "$QLPLUGIN" "$ZIP"
