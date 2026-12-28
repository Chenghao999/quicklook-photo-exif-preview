# raw23_bridge — LibRaw 202611 snapshot bridge

`raw23_bridge.dll` is built from the **official LibRaw 202611 snapshot source** plus our own
`raw23_bridge.cpp`. It is the only binary in the plugin that decodes with the 0.23 snapshot's
module ABI (incompatible with the Sdcb.LibRaw 0.21 wrapper used for other RAW files).

- **LibRaw source**: <https://github.com/LibRaw/LibRaw>, pinned commit
  `a9a14b1970d1` (2026-11-08, version string `0.23.0-Snapshot202611`).
- **Bridge source**: `tools/raw23/raw23_bridge.cpp` (exports `raw23_open`, `raw23_pixels`,
  `raw23_close`, `raw23_version`).
- **Build**: `.github/workflows/raw23.yml` on GitHub Actions `windows-latest` (MSVC x64),
  running `tools/raw23/build_windows.ps1`. Static LibRaw inside our DLL, single-threaded
  (`LIBRAW_NOTHREADS`), no JPEG / LCMS / zlib dependencies (not needed for ARW6 / Nikon HE).
- **Output**: `raw23_bridge.dll` (16-bit linear, camera-white-balanced camera RGB), plus
  `COPYRIGHT`, `LICENSE.LGPL`, `LICENSE.CDDL` copied from the LibRaw source and a
  `BUILD-INFO.txt` with the SHA-256.
- **Vendored copy**: `src/QuickLook.Plugin.PhotoExifPreview/native/raw23/` — updated by
  downloading the `raw23-bridge` artifact of the workflow run and copying its files there.

## Scope

Only these sensor formats are accepted (any other file is rejected and the pipeline continues
with the camera embedded JPEG / LibRaw 0.21 / WIC layers):

| Camera / format | LibRaw unpack function |
| --- | --- |
| Sony Alpha 7 V compressed RAW 2 / HQ (ARW6) | `sony_arw6_load_raw()` |
| Nikon High Efficiency / High Efficiency★ NEF | `nikon_he_load_raw()` |

Decoded at half size; `Raw23Decoder.ConvertLinearCameraToSrgb` applies the camera matrix
(row-normalised so white stays white) and encodes sRGB.

## Monthly check

The `monthly-deps` workflow runs on the 1st of every month and reports whether LibRaw upstream `master`
has moved past the pinned commit. When updating to a newer snapshot, change `LIBRAW_COMMIT` in
`.github/workflows/raw23.yml`, rebuild with `build-raw23`, and replace the files in `native/raw23/`.

## Rebuilding

1. Run the `build-raw23` workflow (Actions → build-raw23 → Run workflow).
2. Download its `raw23-bridge` artifact (`gh run download <run-id> -n raw23-bridge -D raw23-artifact`).
3. Copy `raw23_bridge.dll`, `COPYRIGHT`, `LICENSE.LGPL`, `LICENSE.CDDL`, `BUILD-INFO.txt` into
   `src/QuickLook.Plugin.PhotoExifPreview/native/raw23/` and commit.

To move to a newer LibRaw snapshot: change `LIBRAW_COMMIT` / `LIBRAW_SHA` in the workflow and the
`a9a14b1970d1` references in this folder, `Raw23Decoder.cs` and docs, then rebuild.
