#!/usr/bin/env bash
# Builds QuickLook.Plugin.PhotoPro (Release, net462) and assembles the .qlplugin package
# (a zip with QuickLook.Plugin.Metadata.config at its root, as expected by QuickLook's PluginInstaller).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
if command -v python3 >/dev/null 2>&1; then PY=python3; else PY=python; fi
VERSION="$("$PY" - "$ROOT/packaging/QuickLook.Plugin.Metadata.config" <<'PY'
import re, sys
text = open(sys.argv[1], encoding="utf-8").read()
m = re.search(r"<Version>([^<]+)</Version>", text)
print(m.group(1).strip() if m else "1.0.0")
PY
)"
PROJ="$ROOT/src/QuickLook.Plugin.PhotoPro/QuickLook.Plugin.PhotoPro.csproj"
OUT="$ROOT/src/QuickLook.Plugin.PhotoPro/bin/Release"
STAGE="$ROOT/artifacts/stage/photo"
ART="$ROOT/artifacts"
echo "==> Building QuickLook.Plugin.PhotoPro $VERSION (Release, net462)"
rm -rf "$OUT" "$STAGE" && mkdir -p "$STAGE" "$ART"
dotnet build "$PROJ" -c Release -v q --no-incremental
(cd "$OUT" && find . -type f ! -name "*.pdb" ! -name ".DS_Store" -print0 | while IFS= read -r -d '' f; do
  mkdir -p "$STAGE/$(dirname "$f")"; cp "$f" "$STAGE/$f"
done)
cp "$ROOT/packaging/QuickLook.Plugin.Metadata.config" "$STAGE/QuickLook.Plugin.Metadata.config"
cp "$ROOT/LICENSE" "$STAGE/LICENSE"
cp "$ROOT/THIRD-PARTY-NOTICES.md" "$STAGE/THIRD-PARTY-NOTICES.md"
for required in \
  QuickLook.Plugin.Metadata.config QuickLook.Plugin.PhotoPro.dll PhotoPro.Core.dll QuickLookPro.Geo.dll \
  MetadataExtractor.dll XmpCore.dll System.Memory.dll \
  libheif/x64/libheif.dll libheif/x64/libde265.dll libheif/x64/dav1d.dll \
  libheif/x86/libheif.dll libheif/x86/libde265.dll libheif/x86/dav1d.dll \
  libheif/arm64/libheif.dll libheif/arm64/libde265.dll libheif/arm64/dav1d.dll \
  libraw23/x64/raw23_bridge.dll libraw23/x86/raw23_bridge.dll libraw23/arm64/raw23_bridge.dll \
  Translations.config viewer/index.html viewer/vendor/versions.json; do
  [ -f "$STAGE/$required" ] || { echo "ERROR: missing $required in staged package" >&2; exit 1; }
done
ls "$STAGE"/Geo/geo-data.bin.gz* >/dev/null 2>&1 || { echo "ERROR: missing Geo/geo-data.bin.gz* in staged package" >&2; exit 1; }
[ -f "$STAGE/QuickLook.Common.dll" ] && { echo "ERROR: QuickLook.Common.dll must not be shipped" >&2; exit 1; }
QL="$ART/QuickLook.Plugin.PhotoPro-$VERSION.qlplugin"
ZIP="$ART/QuickLook.Plugin.PhotoPro-$VERSION.zip"
rm -f "$QL" "$ZIP"
if command -v zip >/dev/null 2>&1; then
  (cd "$STAGE" && zip -q -r -X "$QL" . -x "*.DS_Store" -x "__MACOSX/*")
else
  "$PY" - "$STAGE" "$QL" <<'PY'
import os, sys, zipfile
stage, out = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for root, dirs, files in os.walk(stage):
        dirs.sort()
        for name in sorted(files):
            if name == ".DS_Store" or name.startswith("._"): continue
            full = os.path.join(root, name)
            z.write(full, os.path.relpath(full, stage).replace(os.sep, "/"))
PY
fi
cp "$QL" "$ZIP"
ls -lh "$QL" "$ZIP"
