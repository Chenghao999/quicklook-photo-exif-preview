# Testing Plan · Photo Pro

**English** | [简体中文](TESTING.zh-CN.md)

Status: v1.15.0 (2026-12-23). Complements [Support matrix](SUPPORT.md) and [Roadmap](ROADMAP.md).

## 1. What has already been verified

| Area | How | Result |
| --- | --- | --- |
| Core logic | `dotnet test` (xUnit, net8.0, runs on macOS/Linux/Windows) — 317 tests: format routing & magic numbers, JPEG header/orientation probe, synthetic ARW/CR2/NEF/RAF TIFF and CRX (CR3) structures, embedded-JPEG extraction (incl. strip offsets, big endian, out-of-range, IFD loop, CR3 PRVW JPEG/HEVC/truncated/multiple boxes), EXIF parsing (Chinese + English labels/enums, IFD0-stored lens/serial/enums fallback, LensSpecification formatting, SubIFD raw bit depth), orientation resolution rules, 16-bit linear DNG (strips, predictor, downscaling, ColorMatrix1, parallel row decode), CR3 HEVC box parsing (PRVW/THMB, hvcC arrays, IMGD NAL lengths, colr nclx), HEVC Y'CbCr → sRGB and PQ → SDR conversion against lumen-raw reference values, UI language detection (CurrentUICulture → InstalledUICulture → GetUserDefaultUILanguage, Simplified / Traditional / English) and Simplified → Traditional conversion, preview caching (memory LRU, disk cache round-trip/eviction/corruption, BuildCached), XMP star rating (sidecar, embedded, precedence), offline reverse geocoding (synthetic datasets: 25 km rule, most-populous city selection, nearest local suburb in the same region, 150 km remote fallback, fallback country, coastal neighbours, invalid coordinates, corrupt data; real GeoNames lookups for Hangzhou / Tokyo / San Francisco / Sydney / New York / Yellowstone / ocean; Chinese localisation for mainland China and Hong Kong / Macao / Taiwan with mainland official naming; country / admin1-only localisation for other countries (e.g. 日本 / 东京都, 新西兰 / 奥克兰大区) with English city / suburb kept; histogram sampling (RGB / luminance bins, BGR support, sub-sampling budget); GPS TIFF fixture through ExifReader in zh / zh-TW / en), ICC colour management (ICC v2/v4 matrix/TRC parsing, sRGB-equivalence detection, Display P3 → sRGB values, generated built-in Adobe RGB (1998) round-trip and conversion, JPEG APP2 split-segment extraction, HEIF colr prof/rICC extraction, pipeline embedded ICC / EXIF Adobe RGB fallback / embedded ICC precedence), LibRaw 202611 colour conversion (16-bit linear camera RGB → sRGB, row normalisation invariance, neutral grey stays neutral, invalid/singular matrices return null, ARW/NEF/NRW candidate extensions), localisation (`Translations.config` with the same 29 language blocks as QuickLook, every `LocKeys` key present and non-empty in all 29 blocks, zh-CN / zh-TW / en source translations, unknown-locale fallback to en, parent-locale resolution, injected localizer, all 26 non-source language blocks actually translated (more than 200 keys differ from English)), IPTC fields (zh/en), GPS image direction / destination latitude, longitude, bearing / track / speed, Sony Lens ID table, HDR HEIC (Apple gain map metadata parsing, PQ/HLG → SDR tone mapping, invalid inputs, non-HDR untouched), caching / prefetching, cancellation, RAW fallback to WIC, libheif-unavailable fallback | ✅ 317 / 317 pass |
| CI | GitHub Actions `.github/workflows/build.yml` (ubuntu-latest): `dotnet test` + `packaging/pack.sh` + upload `.qlplugin` artifact on every push | ✅ passing (≈40 s) |
| Real-sample CLI (macOS, cross-built net462 plugin) | `PhotoPro.Cli` on real files: Sony Alpha 7 V `A7V06409.ARW` (41 MB, 14-bit, Lossless Compressed RAW 2 → JpgFromRaw 7008 × 4672 + full EXIF), additional Alpha 7 V ARWs, Canon `CR2` (5184 × 3456, applied orientation 6), iPhone DNG (4032 × 3024, applied orientation 6), in-camera Alpha 7 V JPEG, HEIC (EXIF) | ✅ |
| Plugin build | `dotnet build` net462 WPF plugin on macOS (`EnableWindowsTargeting`), package structure checked by `pack.sh` (required DLLs present, `QuickLook.Common.dll` not shipped) | ✅ |
| Release assets | Downloaded the published `.qlplugin` from GitHub and compared SHA-256 with the local build | ✅ |

**Not yet verified (needs Windows):** the WPF panel rendering and interaction, plugin loading inside QuickLook.exe,
and the Windows native DLL paths (LibRaw thumbnail/sensor decode, libheif HEIC/AVIF decode). Everything below
is the plan for that verification.

## 2. Test levels

| Level | When | Who | Tooling |
| --- | --- | --- | --- |
| **T0 — Automated** | Every commit / PR | CI | `dotnet test`, `pack.sh` |
| **T1 — Windows smoke test** | Before each release | Maintainer | Manual checklist (§3) |
| **T2 — Windows format matrix** | Each feature release / when samples arrive | Maintainer + contributors | Manual matrix (§4) |
| **T3 — Native-path verification** | Each release touching native DLLs | Maintainer | Manual + CLI with `PHOTOPRO_LIBRAW_DIR` / `PHOTOPRO_LIBHEIF_DIR` (§5) |
| **T4 — Localisation** | Each release touching UI strings | Maintainer | Manual (§6) |
| **T5 — Robustness / regression** | Each release | Maintainer | Manual (§7) |

## 3. T1 — Windows smoke test

- **Theme**: switch QuickLook to Light / Dark (or Windows apps light / dark mode) and re-open a preview: the image area, EXIF panel, chips, badges and histogram use the matching light (white background, dark text) or dark palette with readable contrast and no leftover dark/light blocks.
 (must pass, first priority)

Environment: Windows 10/11 x64, QuickLook 4.6.0 installed. Prepare one Sony Alpha 7 V ARW (lossless compressed),
optionally a portrait ARW and a lossy *Compressed RAW* ARW, plus one JPEG.

1. **Install**: double-click `QuickLook.Plugin.PhotoPro-1.15.0.qlplugin` → QuickLook installer panel →
   Install → tray icon right-click → Quit → start QuickLook again. Expected: no "plugin failed to load" dialog.
2. **Alpha 7 V ARW**: select it in Explorer and press Space. Expected:
   - full 3:2 frame, upright, no black borders or crop offset;
   - bottom-left badge: `Camera embedded JPEG · JpgFromRaw · 7008 × 4672 · full size · 14-bit · Sony Lossless Compressed RAW 2`
     (English UI: `Camera embedded JPEG · JpgFromRaw · 7008 × 4672 · full size · 14-bit · Sony Lossless Compressed RAW 2`);
   - right panel: chips `Shutter 1/250 s`, `Aperture f/4`, `ISO 100`, `35mm equiv. 200 mm`;
   - camera `Sony ILCE-7M5`, lens `FE 70-200mm F4 Macro G OSS II`, date `2026-11-29 16:48:57.865 (UTC+08:00)`;
   - **All EXIF tags (N)** expands the full list without freezing.
   - **Location** (photo with GPS): shows `Country / Region / City / Suburb` in English (e.g. `China / Zhejiang / Hangzhou / Mishixiang`) above latitude, longitude and altitude; in Chinese UI mainland China shows official full Chinese names (`中国 / 浙江省 / 杭州市 / 米市巷街道`; Luoyang → `中国 / 河南省 / 洛阳市 / 洛龙区`, including ethnic autonomous names such as 瀍河回族区) and Hong Kong / Macao / Taiwan show `中国 / 香港特别行政区 / 香港 / 旺角`, `中国 / 澳门特别行政区 / 澳门 / 大堂区`, `中国 / 台湾省 / 台北 / 内湖`; the first GPS photo in a QuickLook session takes a little longer while the embedded dataset loads.
3. **Portrait ARW**: upright, not rotated twice; window is taller than wide.
4. **Lossy Compressed RAW** ARW: still shows the full-size embedded JPEG (same badge text).
5. **Panel toggle**: click the top-right button; click once inside the window and press `I`; both toggle the panel. Press `R` / `Shift+R` / click `Rotate (R)` to rotate the preview (angle badge shown; `Ctrl+R` resets; zoom / pan stay usable; the file is not modified).
6. **Resize**: drag the window; image keeps its aspect ratio, no clipping of the panel.
7. **Viewer chrome**: title bar shows the file name; Space/Esc still close the window; switching files quickly does
   not leak the old preview or throw.
8. **Log check**: `%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log` has no new entries.

## 4. T2 — Windows format matrix

For every row: open the file with Space; record pass/fail, the badge text, whether the EXIF panel is filled, and a
screenshot if something is off. Samples marked ⬜ are still needed from contributors.

### 4.1 Standard images

| File | Expected preview | Expected EXIF | Status |
| --- | --- | --- | --- |
| JPEG (Alpha 7 V) | WIC original, upright | chips + camera + lens | ⬜ Windows |
| JPEG (portrait, Orientation 6/8) | auto-rotated | orientation applied | ⬜ Windows |
| PNG (no EXIF) | WIC | dimensions only, no chips | ⬜ Windows |
| TIFF 8-bit / 16-bit | WIC | dimensions | ⬜ Windows |
| BMP, GIF (first frame) | WIC | dimensions | ⬜ Windows |
| WebP | WIC (WebP extension) | dimensions / EXIF | ⬜ Windows |
| HEIC (iPhone or camera, with EXIF) | libheif decode (badge `libheif decode`), fallback WIC | chips + camera + lens | ⬜ Windows |
| HEIC on a system without HEIF/HEVC Store extensions | must still decode via bundled libheif | same | ⬜ Windows |
| AVIF | libheif + dav1d | dimensions | ⬜ Windows |

### 4.2 Camera RAW

| Brand / sample | File | Expected preview source | Status |
| --- | --- | --- | --- |
| Sony Alpha 7 V ARW (landscape, portrait, lossy) | own files | Embedded JPEG `JpgFromRaw` | ⬜ Windows (CLI ✅) |
| Sony ARW other body (e.g. A7 III / A7R V …) | needed | Embedded JPEG or LibRaw | ⬜ need sample |
| Canon CR2 | `IMG_0170.CR2` | TIFF JPEG Strip + orientation 6 | ⬜ Windows (CLI ✅) |
| Canon CR3 (R / R5 / R6 …) | needed | LibRaw thumbnail (or half-size decode) | ⬜ need sample |
| Canon CR3 HDR-PQ (R5 Mark II HDR mode) | needed | `CR3 HEVC preview · HDR PQ → SDR · libde265 decode` (Psvm/THMB HEVC box parsed, PQ tonemapped to SDR); fallback LibRaw/WIC | ⬜ need sample |
| Nikon NEF (incl. High Efficiency Z 8/Z 9/Z 50 II/Z 5 II) | needed | Embedded JPEG | ⬜ need sample |
| Nikon NRW | needed | Embedded JPEG / LibRaw | ⬜ need sample |
| Fujifilm RAF (X-Trans) | needed | RAF embedded JPEG | ⬜ need sample |
| Panasonic RW2 / RAW | needed | LibRaw thumbnail | ⬜ need sample |
| Olympus / OM System ORF | needed | LibRaw thumbnail | ⬜ need sample |
| Pentax PEF, Samsung SRW | needed | Embedded JPEG / LibRaw | ⬜ need sample |
| Leica RWL / DNG | needed | DNG path | ⬜ need sample |
| Hasselblad 3FR / FFF | needed | Embedded JPEG / LibRaw | ⬜ need sample |
| Phase One IIQ, Leaf MOS, Mamiya MEF | needed | Embedded JPEG / LibRaw | ⬜ need sample |
| Epson ERF, Minolta MRW, Kodak DCR / KDC | needed | Embedded JPEG / LibRaw | ⬜ need sample |
| DNG (iPhone, Adobe, camera) | own sample | Embedded JPEG + orientation 6 | ⬜ Windows (CLI ✅) |
| DNG 16-bit linear RGB (LUMEN RAW export) | produce with LUMEN RAW | `16-bit linear DNG`, linear → sRGB | ⬜ Windows (unit tests ✅) |

## 5. T3 — Native path verification on Windows

| Path | How to force it | Expected |
| --- | --- | --- |
| LibRaw thumbnail | A RAW with no standard TIFF preview (e.g. CR3, ORF, RW2) | Badge `LibRaw thumbnail`; if it fails the panel says so and WIC is tried |
| LibRaw half-size sensor decode | RAW without embedded preview | Badge `LibRaw sensor decode · half size` |
| libheif decode | HEIC/AVIF on a machine without Store HEIF extensions | Badge `libheif decode` |
| libde265 HEVC (CR3 HDR-PQ) | CR3 shot with HDR PQ (e.g. EOS R5 Mark II HDR mode) | Badge `CR3 HEVC preview · … · HDR PQ → SDR · libde265 decode`; colours look like the camera's SDR rendering (no pink/green cast); worker threads decode without error (log has no libde265 warnings) |
| Missing VC++ runtime | (VM without VC++ 2015–2022 x64) | Alpha 7 V ARW still previews (embedded JPEG); LibRaw/libheif show a clear error message |
| CLI on Windows | `PHOTOPRO_LIBRAW_DIR=<plugin>\libraw PHOTOPRO_LIBHEIF_DIR=<plugin>\libheif dotnet run --project src/PhotoPro.Cli -c Release -- sample.cr3 --lang en` | Reports `Source: LibRaw thumbnail/sensor decode`, `libheif decode`, or `CR3 HEVC preview` for HDR-PQ CR3 |

## 6. T4 — Localisation checks

1. With the Windows display language = 中文（简体）: panel headings are `拍摄参数 / 器材 / 图像与文件 / 时间 / 位置 /
   作者与版权`, chips `快门 / 光圈 / ISO / 焦距 / 曝光补偿`, button `隐藏信息 (I)`, enumerated values in Chinese.
2. With display language = 中文（繁體）(zh-TW / zh-HK): panel headings are `拍攝參數 / 器材 / 影像與檔案 / 時間 / 位置 /
   作者與版權`, chips `快門 / 光圈 / ISO / 焦距 / 曝光補償`, button `隱藏資訊 (I)`, values like `手動 (M)`,
   `多重測光（評價測光）`, `關閉（未閃光）`. On a Chinese Windows the panel must stay Chinese even if the host thread's
   `CurrentUICulture` reports English (the `InstalledUICulture` / `GetUserDefaultUILanguage()` fallback).
3. With display language = English: `Shooting / Gear / Image & file / Time / Location / Author & copyright`,
   chips `Shutter / Aperture / ISO / Focal length / Exposure comp.`, button `Hide info (I)`, values like
   `Manual (M)`, `Multi-segment / evaluative`, `Off, did not fire`.
4. Other display languages (e.g. 日本語, Deutsch): the plugin ships `Translations.config` with all 29 QuickLook language blocks and reads it with `QuickLook.Common.Helpers.TranslationHelper`; unknown languages / missing keys fall back exact locale → parent language → `en` → key. The 26 other blocks contain complete machine translations (first pass; native-speaker corrections welcome) and should display that language without errors; `TranslationsConfigTests` enforces that all keys are present and translated.
5. CLI: `--lang zh`, `--lang zh-tw` (or `zh-Hant`) and `--lang en` produce the matching labels; any other locale name (e.g. `--lang ja`, `--lang de`) resolves through the same `Translations.config` (English fallback when untranslated).

## 7. T5 — Robustness and regression

- Empty / truncated / renamed file (`foo.arw` that is really a text file) → error panel with a readable message, no crash.
- File locked by another program or being copied → preview still opens or shows an error, no crash.
- Path with Chinese characters, spaces, `#`, `%` → opens correctly.
- Folder with mixed RAW/JPG/PNG/TIFF/HEIC → arrows/Space through files quickly; each switches cleanly.
- Panel wheel scrolling; the "All EXIF tags" list scrolls inside the panel.
- Memory: opening 20 × 33 MP ARW in a row keeps QuickLook responsive (no growing memory from leaked bitmaps).
- Performance / multi-core: while a 33 MP ARW or a large linear DNG decodes, the window keeps redrawing (bitmap decoding is off the UI thread); Task Manager shows short multi-core bursts for large linear DNGs and CR3 HEVC; holding Space to flip through 10+ files quickly leaves no stuck busy indicator and no stale picture; CPU returns to idle afterwards.
- QuickLook log has no new exceptions after any of the above.

## 8. Defect report template

```
- Windows version / QuickLook version:
- File: camera model, extension, approximate size (do not attach personal photos publicly; a small description or a
  synthetic/CC0 sample is enough):
- Expected vs actual (badge text, panel contents, screenshot):
- Log tail from %AppData%\pooi.moe\QuickLook\QuickLook.Exception.log:
- Display language:
```

## 9. Sample collection plan (community)

Needed first: **Canon CR3 (incl. R5 Mark II HDR), Nikon NEF (incl. High-Efficiency), Fujifilm RAF, Olympus ORF,
Panasonic RW2, Pentax PEF, Samsung SRW, Leica RWL, Hasselblad 3FR/FFF, Phase One IIQ, Leaf MOS, Mamiya MEF,
Epson ERF, Minolta MRW, Kodak DCR/KDC**, and portrait ARWs. Each sample is verified with the CLI first
(`--out-dir`), then on Windows; once a brand passes, its row in [SUPPORT](SUPPORT.md) is marked verified.

A repository issue template for "sample / bug report" is on the roadmap.

## 10. Release regression checklist

1. `dotnet test` — all green.
2. `PHOTOPRO_TEST_ARW=<real Alpha 7 V ARW> dotnet test --filter RealSonyA7M5Arw_WhenProvidedViaEnvironment` — green.
3. CLI spot check: Alpha 7 V ARW, CR2, DNG, JPEG, HEIC, a linear DNG, a PSD/PSB, an `.ai`, an `.lrcat`, a `.kra`, a `.sketch`, `--lang zh` and `--lang en`.
4. Version synchronised in `packaging/QuickLook.Plugin.Metadata.config` and both `.csproj` files; README asset
   names updated.
5. `./packaging/pack.sh`; install the `.qlplugin` on Windows and repeat T1.
6. Publish the GitHub release with `.qlplugin` + `.zip`; verify the downloaded asset SHA-256 against the local file.
7. Update [SUPPORT](SUPPORT.md) / this document if any status changed.
