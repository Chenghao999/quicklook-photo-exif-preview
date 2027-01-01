#!/usr/bin/env bash
# Builds a QuickLook plugin in Release and assembles the .qlplugin package
# (a zip with QuickLook.Plugin.Metadata.config at its root, as expected by
# QuickLook's PluginInstaller).
#
# Usage: packaging/pack.sh [--plugin photo|video|audio|all]   (default: photo)
#   photo  QuickLook.Plugin.PhotoPro  (display name: Photo Pro; v3.x)
#   video  QuickLook.Plugin.VideoPro          (display name: Video Pro; skeleton)
#   audio  QuickLook.Plugin.AudioPro          (display name: Audio Pro; skeleton)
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

PLUGIN="photo"
while [ $# -gt 0 ]; do
    case "$1" in
        --plugin)
            PLUGIN="${2:-}"
            shift 2
            ;;
        --plugin=*)
            PLUGIN="${1#--plugin=}"
            shift
            ;;
        -h|--help)
            sed -n '2,10p' "$0"
            exit 0
            ;;
        *)
            echo "ERROR: unknown argument: $1 (use --plugin photo|video|audio|all)" >&2
            exit 1
            ;;
    esac
done

read_version() {
    "$PY" - "$1" <<'PY'
import re, sys
text = open(sys.argv[1], encoding="utf-8").read()
match = re.search(r"<Version>([^<]+)</Version>", text)
print(match.group(1).strip() if match else "1.0.0")
PY
}

ART="$ROOT/artifacts"
mkdir -p "$ART"

# copy_output <output dir> <stage dir>: copy build output except symbols and macOS metadata.
copy_output() {
    local out="$1" stage="$2"
    rm -rf "$stage"
    mkdir -p "$stage"
    (cd "$out" && find . -type f ! -name "*.pdb" ! -name ".DS_Store" -print0 | while IFS= read -r -d '' f; do
        mkdir -p "$stage/$(dirname "$f")"
        cp "$f" "$stage/$f"
    done)
}

# make_package <stage dir> <artifact base path>: zip the staged files into .qlplugin and .zip.
make_package() {
    local stage="$1" qlplugin="$2"
    local zip="${qlplugin%.qlplugin}.zip"
    rm -f "$qlplugin" "$zip"
    if command -v zip >/dev/null 2>&1; then
        (cd "$stage" && zip -q -r -X "$qlplugin" . -x "*.DS_Store" -x "__MACOSX/*")
    else
        # Windows runners (Git Bash) may not ship the zip tool: use Python's zipfile instead.
        local stage_arg="$stage" out_arg="$qlplugin"
        if command -v cygpath >/dev/null 2>&1; then
            stage_arg="$(cygpath -w "$stage")"
            out_arg="$(cygpath -w "$qlplugin")"
        fi
        "$PY" - "$stage_arg" "$out_arg" <<'PY'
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
    cp "$qlplugin" "$zip"
    echo "==> Packaged:"
    ls -lh "$qlplugin" "$zip"
}

require_files() {
    local stage="$1"
    shift
    for required in "$@"; do
        if [ ! -f "$stage/$required" ]; then
            echo "ERROR: missing $required in staged package" >&2
            exit 1
        fi
    done
}

forbid_host_assemblies() {
    local stage="$1"
    for forbidden in QuickLook.Common.dll; do
        if [ -f "$stage/$forbidden" ]; then
            echo "ERROR: $forbidden must not be shipped (the host provides it)" >&2
            exit 1
        fi
    done
}

pack_photo() {
    local config="$ROOT/packaging/QuickLook.Plugin.Metadata.config"
    local version proj out stage
    version="$(read_version "$config")"
    proj="$ROOT/src/QuickLook.Plugin.PhotoPro/QuickLook.Plugin.PhotoPro.csproj"
    out="$ROOT/src/QuickLook.Plugin.PhotoPro/bin/Release"
    stage="$ART/stage/photo"

    echo "==> Building QuickLook.Plugin.PhotoPro $version (Release, net462)"
    # Remove stale outputs first: PreserveNewest leaves older-dated native files (and removed
    # dependencies) behind, which would otherwise end up in the package.
    rm -rf "$out"
    dotnet build "$proj" -c Release -v q

    copy_output "$out" "$stage"
    cp "$config" "$stage/QuickLook.Plugin.Metadata.config"
    cp "$ROOT/LICENSE" "$stage/LICENSE"
    cp "$ROOT/THIRD-PARTY-NOTICES.md" "$stage/THIRD-PARTY-NOTICES.md"

    require_files "$stage" \
        QuickLook.Plugin.Metadata.config \
        QuickLook.Plugin.PhotoPro.dll \
        PhotoPro.Core.dll \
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
        viewer/vendor/versions.json
    if ! ls "$stage"/Geo/geo-data.bin.gz* >/dev/null 2>&1; then
        echo "ERROR: missing Geo/geo-data.bin.gz* in staged package" >&2
        exit 1
    fi
    forbid_host_assemblies "$stage"
    make_package "$stage" "$ART/QuickLook.Plugin.PhotoPro-$version.qlplugin"
}

# pack_media <video|audio> <AppName>: shared layout of the media plugin packages.
pack_media() {
    local kind="$1" app="$2"
    local config="$ROOT/packaging/${kind}pro/QuickLook.Plugin.Metadata.config"
    local version proj out stage
    version="$(read_version "$config")"
    proj="$ROOT/src/QuickLook.Plugin.$app/QuickLook.Plugin.$app.csproj"
    out="$ROOT/src/QuickLook.Plugin.$app/bin/Release"
    stage="$ART/stage/$kind"

    echo "==> Building QuickLook.Plugin.$app $version (Release, net462)"
    rm -rf "$out"
    # --no-incremental: the output folder was just removed, so copy-local dependencies must be
    # written again even when obj/ still looks up to date.
    dotnet build "$proj" -c Release -v q --no-incremental

    copy_output "$out" "$stage"
    cp "$config" "$stage/QuickLook.Plugin.Metadata.config"
    cp "$ROOT/LICENSE" "$stage/LICENSE"
    cp "$ROOT/THIRD-PARTY-NOTICES.md" "$stage/THIRD-PARTY-NOTICES.md"

    require_files "$stage" \
        QuickLook.Plugin.Metadata.config \
        QuickLook.Plugin.$app.dll \
        MediaPreview.Core.dll \
        Translations.config \
        LibVLCSharp.dll \
        QuickLook.MediaInfo.dll \
        libvlc/win-x64/libvlc.dll \
        runtimes/win-x64/native/MediaInfo.dll
    if [ "$app" = "VideoPro" ]; then
        require_files "$stage" PhotoPro.Core.dll Geo/geo-data.bin.gz.part00
    fi
    if [ "$app" = "AudioPro" ]; then
        require_files "$stage" TagLibSharp.dll
    fi
    forbid_host_assemblies "$stage"
    make_package "$stage" "$ART/QuickLook.Plugin.$app-$version.qlplugin"
}

case "$PLUGIN" in
    photo) pack_photo ;;
    video) pack_media video VideoPro ;;
    audio) pack_media audio AudioPro ;;
    all)   pack_photo; pack_media video VideoPro; pack_media audio AudioPro ;;
    *) echo "ERROR: unknown plugin '$PLUGIN' (use photo|video|audio|all)" >&2; exit 1 ;;
esac
