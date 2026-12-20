#!/usr/bin/env bash
# Builds the QuickLook plugin in Release and assembles the .qlplugin package
# (a zip with QuickLook.Plugin.Metadata.config at its root, as expected by
# QuickLook's PluginInstaller).
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
VERSION="$(python3 - "$ROOT/packaging/QuickLook.Plugin.Metadata.config" <<'PY'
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
    Sdcb.LibRaw.dll \
    System.Memory.dll \
    libraw/libraw.dll \
    libraw/jpeg8.dll \
    libraw/lcms2.dll \
    libraw/zlib1.dll \
    libheif/libheif.dll \
    libheif/libde265.dll \
    libheif/dav1d.dll; do
    if [ ! -f "$STAGE/$required" ]; then
        echo "ERROR: missing $required in staged package" >&2
        exit 1
    fi
done
if [ -f "$STAGE/QuickLook.Common.dll" ]; then
    echo "ERROR: QuickLook.Common.dll must not be shipped (the host provides it)" >&2
    exit 1
fi

QLPLUGIN="$ART/QuickLook.Plugin.PhotoExifPreview-$VERSION.qlplugin"
ZIP="$ART/QuickLook.Plugin.PhotoExifPreview-$VERSION.zip"
rm -f "$QLPLUGIN" "$ZIP"

(cd "$STAGE" && zip -q -r -X "$QLPLUGIN" . -x "*.DS_Store" -x "__MACOSX/*")
cp "$QLPLUGIN" "$ZIP"

echo "==> Packaged:"
ls -lh "$QLPLUGIN" "$ZIP"
