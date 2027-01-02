# Roadmap · What to change next

**English** | [简体中文](ROADMAP.zh-CN.md)

Status: v1.15.0 (2026-12-28). Companion to [Support matrix](SUPPORT.md) and [Testing plan](TESTING.md).
Priorities: **P0** = blocks a trustworthy release, **P1** = next feature release, **P2** = nice to have.
Items marked ⬜ are not started; ✅ done.

## P0 — Windows verification and fixes

- ✅ **v1.6.2 real Windows regression confirmed (2026-12-24):** the user verified on a real Windows machine that the GPS place-name rows (country / region / city / suburb) and the EXIF panel render correctly.
- ⬜ Install the v1.6.2 `.qlplugin` on Windows 10/11 x64 with QuickLook 4.6.0 and run the full T1 checklist
  ([Testing plan §3](TESTING.md#3-t1--windows-smoke-test-must-pass-first-priority)).
- ⬜ Verify the WPF panel rendering (fonts, dark palette, scroll, toggle button, `I` shortcut) and fix anything that
  differs from the design — the UI has only been compile-checked on macOS so far.
- ⬜ Verify the native DLL paths on Windows: LibRaw thumbnail/half-size decode (CR3/ORF/RW2 samples), libheif
  HEIC/AVIF decoding and libde265 CR3 HEVC decoding; confirm the VC++ 2015–2022 x64 runtime error message when it is missing.
- ⬜ Capture real Windows screenshots (Chinese + English UI, Alpha 7 V ARW with EXIF panel) and add them to the READMEs.

### Windows test findings (2026-12-21, v1.2.0 on real hardware)

- ✅ Sony Alpha 7 V (ILCE-7M5) ARW, iPhone HEIC and Nikon NEF: preview + EXIF panel work on Windows.
- ✅ **Fixed: some Canon CR3 files did not open.** Reported with a folder of CR3s (32.3 MP,
  6960 × 4640 sensor, ~41 MB, Orientation 8). The CRX container's `PRVW` box holds a plain 1620 × 1080 JPEG
  (`FF D8 … FF D9`, 735,965 bytes), not HEVC, so `EmbeddedPreviewExtractor` (TIFF / RAF only) returned null,
  `Cr3HevcPreview` found no `hvcC`, LibRaw 0.21.1 does not know the camera, and the WIC fallback could not decode
  CR3. `EmbeddedPreviewExtractor` now parses the CRX `PRVW` box (first 4 MiB; width/height/length fields; JPEG
  payload check) and picks the largest JPEG preview — this works for every CR3 with a JPEG preview regardless of
  LibRaw camera support, while HEVC (`hvcC`) PRVW payloads are still left to `Cr3HevcPreview`. Unit tests build
  synthetic CRX files (JPEG preview, HEVC payload, truncated box, two PRVW boxes, pipeline routing); verified with the
  real CR3 sample via the CLI (`CR3 PRVW · 1620 × 1080 · preview size`, Orientation 8 applied) and an older
  CR3 sample; confirm in the Windows UI with the next build.
- ✅ **Resolved: Canon CR2 preview appeared very dark on Windows.** Reported with a set of Canon CR2 files from a 2016
  folder (162 CR2s sharing the same layout; on macOS the IFD0 full-size preview, 5184 × 3456, 2,590,969 bytes, mean
  luma ≈ 139/255, is extracted correctly). No CR2-specific code change was made — the files preview normally again
  on Windows with v1.2.1. If it recurs, check the bottom-left source badge (`相机内嵌 JPEG · TIFF JPEG Strip ·
  5184 × 3456 · 全尺寸` vs `LibRaw …` / `系统 WIC / RAW 扩展（回退）`) to see which path the Windows run took.
- ✅ **Fixed: plugin UI was English on a Chinese Windows with Chinese QuickLook.** `UiText.DetectLanguage()` only
  checked `CultureInfo.CurrentUICulture` (the same value QuickLook's own `TranslationHelper` reads; v1.0.0 was
  Chinese-only, v1.1.0+ switched on CurrentUICulture). It now goes through `UiLanguageDetector`: CurrentUICulture →
  `CultureInfo.InstalledUICulture` → Win32 `GetUserDefaultUILanguage()` (primary language 0x04 = Chinese; zh-CN /
  zh-SG → 简体中文, zh-TW / zh-HK / zh-MO → 繁體中文), so a Chinese display language always gets Chinese. Unit tests
  cover the full fallback chain; confirm on the Chinese Windows machine with the next build.
- ✅ **Added Traditional Chinese (繁體中文) UI.** zh-TW / zh-HK / zh-MO / zh-Hant* display languages now get Traditional
  Chinese instead of being treated as Simplified: `UiLanguage.ChineseTraditional` + `ChineseTraditional.cs`
  (phrase table for Taiwan/HK wording such as 文件 → 檔案, 信息 → 資訊, 软件 → 軟體, 扩展 → 擴充功能, 插件 → 外掛程式, plus
  a Simplified → Traditional character map) is applied inside `Localized.Pick`, so every UI string, EXIF label,
  enumerated value, badge and error message is covered; the WPF font list adds Microsoft JhengHei for Traditional
  Windows; the CLI accepts `--lang zh-tw` / `zh-Hant`. Unit tests cover representative strings and the detector.

- ✅ **Fixed: portrait JPEGs opened in a landscape window with black bars on both sides.** `PreviewSizing`
  probed the WIC header size (stored 7008 × 4672) without applying EXIF Orientation, then the panel rotated the
  photo upright (Orientation 8/6) inside a landscape canvas. The sizing probe now reads the JPEG APP1 Orientation
  (first 256 KiB) and swaps width/height for Orientation 5–8; CR3 JPEG previews (no TIFF orientation tag in the
  `PRVW` box) read the RAW orientation from the container in the same way. RAW files already got a portrait window
  from the IFD0 orientation. Verified the header probe on 56 portrait files (29 × Orientation 8, 2 × Orientation 6,
  25 landscape); confirm in the Windows UI with the next build.

- ✅ **Fixed: some Canon JPEGs did not show the lens model.** Some in-camera JPEGs (e.g. portrait
  `IMG_0107.JPG`) store `LensModel` / `LensSpecification` / `BodySerialNumber` / `CameraOwnerName` /
  `ExposureMode` / `WhiteBalance` / `SceneCaptureType` / `CustomRendered` / tone tags in **IFD0** instead of the Exif
  IFD; `ExifReader` only searched the Exif IFD, so the lens line (under the camera name and in the 器材 section),
  body serial number and those shooting enums were blank. The reader now searches the Exif IFD first and falls back
  to IFD0 (RAW-only sensor-grid / Sony / BitsPerSample lookups stay Exif-IFD-only). Verified with the real
  `IMG_0107.JPG` pair and 20 sampled JPEGs (all show `EF24-105mm f/4L IS USM`); unit test builds an IFD0-lens TIFF.

- ✅ **Star rating editing (v1.2.14).** `Ctrl` + `0`–`5` or clicking a star in the panel writes `xmp:Rating` to a Lightroom-style `.xmp` sidecar (existing sidecar updated in place, other fields preserved; `NAME.xmp` created when none exists; the photo itself is never modified). The rating is shown in the panel and as a ★ badge in the photo's top-left corner, and the memory / disk caches are refreshed. 10 new unit tests (230 total); WPF interaction needs confirmation on Windows.
- ✅ **Top chips fixed to a 2 × 2 layout.** Row 1: `等效焦距` / `35mm equiv.` + `光圈` / `Aperture`; row 2: `快门` / `Shutter` + `ISO`. Exposure compensation is no longer shown as a chip (it stays in the Shooting section); missing values keep their cell as `—` so positions never shift. (v1.2.12) Chip values were enlarged to 19 px; the camera model is bold at the same size and the lens line uses that size too. (v1.2.13)
- ✅ **Top focal-length chip now shows the 35 mm equivalent.** The chips row displays `等效焦距` / `35mm equiv.`
  from `Focal35` (real focal length stays in the Shooting section together with the 35 mm equivalent row). When a
  camera does not write EXIF `FocalLengthIn35mmFormat` (e.g. an APS-C 1.6× body), `ExifReader` derives the
  equivalent from `FocalPlaneXResolution` + `FocalPlaneResolutionUnit` + EXIF image size (24 mm → 38 mm,
  28 mm → 44 mm; full-frame bodies 24 mm → 24 mm; Alpha 7 V uses the EXIF tag). Unit tests build focal-plane TIFFs. Confirmed in the Windows UI (v1.2.4).

- ✅ **Lens specification formatting and raw bit depth from TIFF SubIFDs (Apple ProRAW DNG).**
  `LensSpecification` (0xA432, four RATIONALs) is now formatted readably instead of MetadataExtractor's raw
  fractions — iPhone ProRAW DNG: `2.22-16.89mm f/1.78-2.8` (was `1551800/699009-1081/64mm f/1.8-2.8`);
  equal min/max collapse (`70mm f/4`), aperture 0 is omitted (`24-105mm`). New `TiffSubIfdReader` parses
  TIFF SubIFDs via tag 0x014A and reads `BitsPerSample` of the CFA / LinearRaw SubIFD, so the RAW bit depth is the
  sensor's instead of IFD0's 8-bit preview: iPhone ProRAW DNG now reports `10-bit` / `位深 10 bit` (previously
  `8-bit`), Sony Alpha 7 V ARW stays 14-bit. Note: Sony Alpha 7 V ARW/JPG EXIF carries only `BodySerialNumber` (0xA431) and
  no `LensSerialNumber` (0xA435), so the panel correctly omits the lens serial number for those files (some other
  bodies store it and it is shown). 5 new unit tests (201 total).

## P1 — Viewer zoom shortcuts and remembered panel — implemented in the next build

- ✅ `1` key: toggle the photo to **100%** (1 bitmap pixel = 1 DIP); pressing it again returns to fit-to-window.
- ✅ Hold **Ctrl** to zoom: Ctrl + mouse wheel (about the pointer) and Ctrl + `+` / `-` (about the view centre), limited
  to 5%–800%; when zoomed in, drag with the left mouse button or scroll the wheel (Shift + wheel horizontally) to pan.
  A badge at the bottom-right shows the zoom percentage; every new photo starts fit-to-window.
- ✅ Pressing `I` (or the top-right button) to hide the EXIF panel is now remembered: the state is stored through
  QuickLook's `SettingHelper` (domain `QuickLook.Plugin.PhotoPro`, file
  `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin.PhotoPro.config`), so the next preview and a restarted
  QuickLook keep the panel hidden/visible. Needs confirmation in the Windows UI (WPF-only code, not unit-tested).
- ✅ **Pin on top button**: a `置顶` / `Pin on top` button next to the top-right info toggle flips the QuickLook viewer
  window's `Topmost` and saves it to QuickLook's own `Topmost` setting, so the window stays always-on-top for the
  next preview and after a restart; the label shows `已置顶` / `Pinned` while active. WPF-only; confirm in Windows UI.
- ✅ **Fixed: window width when the EXIF panel is hidden.** `Plugin.Prepare` always added the 348 px panel width to
  the preferred window size, so after hiding the panel with `I` the next preview still opened at the show-panel
  width (black space beside the photo). The preferred width now only includes the panel when it is visible.
  way to pan the zoomed image; reset to fit when switching files.

## P1 / P2 — Next-stage plan (ordered 2026-12-24)

Ordered from highest to lowest priority; ✅ done, ⬜ not started.

| Order | Priority | Item | Scope and acceptance criteria |
| --- | --- | --- | --- |
| 1 | ✅ Done | Real Windows regression (v1.6.2) | The user confirmed on a real Windows machine that the v1.6.2 GPS place-name rows (country / region / city / suburb) and the EXIF panel render correctly (2026-12-24). |
| 2 | ✅ Done (2026-12-25) | Windows CI | `.github/workflows/build.yml` now uses an `ubuntu-latest` / `windows-latest` matrix running `dotnet test` + `pack.sh` on both; `pack.sh` falls back to `python` and Python `zipfile` when `zip` is missing (Git Bash compatible); only the ubuntu job uploads release assets to avoid duplicate uploads. |
| 3 | ✅ Done (2026-12-25) | Image rotation | Implemented: `R` rotates 90° clockwise, `Shift+R` counter-clockwise, `Ctrl+R` resets back to the EXIF orientation; top-right `Rotate (R)` button rotates clockwise. Affects the current preview only, never writes to the file, resets on the next photo; 90° / 270° width-height swap and zoom / pan coordinates are handled, and a bottom-right badge shows the angle (`Rotated 90°`); WPF interaction awaits confirmation on Windows. |
| 4 | ✅ Done (2026-12-24) | Mainland China place-name localisation | Implemented: **data generated ourselves from original sources only** (Chinese aliases embedded in GeoNames `cities500`, GeoNames `CN` full dump ADM2/ADM3/ADM4 official full names, `admin1CodesASCII`, `countryInfo`; official province table; OpenCC for Traditional; `pypinyin` matches the English name when several Chinese aliases exist). Chinese UI (Simplified / Traditional) shows official full names `中国 / 浙江省 / 杭州市 / 米市巷街道`, `中国 / 河南省 / 洛阳市 / 洛龙区`, `瀍河回族区` (ethnic autonomous names preserved), `中国 / 云南省 / 碱水 / 桂山`; English UI stays English. **Hong Kong / Macao / Taiwan use the mainland official naming**: Taiwan `台湾省` (Traditional `台灣省`), Hong Kong `香港特别行政区` (Traditional `香港特別行政區`), Macao `澳门特别行政区` (Traditional `澳門特別行政區`), all with country field `中国`; when the nearest place is in HK / MO / TW the city is chosen inside that territory so Macao is not captured by Zhuhai nor Hong Kong by Shenzhen. 15,285 of 16,478 China-region rows have Chinese names; the rest fall back to English. Dataset format v3 (gzip ~4.66 MB, package ~8.3 MB), disk cache format bumped to 5, 8 new unit tests (268 total); also a tool `tools/geonames/build_immich_geodata.py` for a Chinese-localised Immich geodata pack using the original point set. |
| 5 | ✅ Done (2026-12-25) | Issue templates | Added `.github/ISSUE_TEMPLATE/bug_report.yml` (Windows / QuickLook / plugin version, format, steps, log excerpt, privacy warning) and `sample_submission.yml` (camera / format / compression / link / privacy & permission checkboxes) plus `config.yml`. |
| 6 | P1 | README screenshots and GIF | Take real Windows screenshots in Simplified Chinese / Traditional Chinese / English with the full EXIF panel (including the GPS place-name rows) on an Alpha 7 V ARW sample, add them to both READMEs, and record a short demo GIF. |
| 7 | ✅ Done (2026-12-25) | Other regions: localise country and region only | Implemented: country and admin1 region Chinese names for all countries come from the original GeoNames `alternateNamesV2` (matched by the geonameid in `admin1CodesASCII` / `countryInfo`, preferring preferred / non-short / non-colloquial / non-historic entries), converted to Traditional with OpenCC; 2,589 of 4,055 target ids matched, the rest fall back to English. City and suburb names in other countries intentionally stay English (see README rationale: literal translations often differ from names locals, tourists and the Chinese-language internet actually use, e.g. Auckland City, Mission Bay). 1 new unit test (275 total), disk cache format bumped to 6. |
| 8 | ✅ Done (2026-12-25) | Automated release | Added `tools/release.py <version> --notes-file <notes>`: sync versions (metadata, both `.csproj`, README/docs) → `dotnet test` + `pack.sh` → commit → create draft Release → push so CI attaches assets → download `SHA256SUMS.txt` into the notes → publish as Latest. Verified with `--help` / syntax; the first real run will be the next release. |
| 9 | ✅ Done (2026-12-24) | Histogram | Implemented: `H` key or the top-right `Histogram (H)` button shows / hides a histogram in the EXIF panel below the camera & lens lines; the button at the histogram's top-right switches between `RGB` (RGB + luminance) and `White` (luminance only); off by default and remembered through `SettingHelper`. A background sampler downscales previews larger than 1024 px and samples up to ~200k pixels into 256-bin `HistogramData` (Rec.709 luminance); WPF `HistogramView` draws it as vectors. 4 new unit tests (272 total); WPF interaction needs confirmation on Windows. |

Data-source principle: all Chinese place names are generated ourselves from original sources (GeoNames cities500 / alternateNamesV2 / admin1CodesASCII / admin2Codes / countryInfo, optionally the GeoNames CN full dump; Natural Earth country boundaries); no third-party curated geodata is copied. GeoNames attribution stays in `THIRD-PARTY-NOTICES.md`. In Chinese UI, Hong Kong / Macao / Taiwan are grouped under China: Taiwan = 「台湾省」 (Traditional: 「台灣省」), Hong Kong = 「香港特别行政区」 (Traditional: 「香港特別行政區」), Macao = 「澳门特别行政区」 (Traditional: 「澳門特別行政區」); politically incorrect labels are not allowed, and the Simplified → Traditional table must cover 台湾省 → 台灣省, 香港特别行政区 → 香港特別行政區 and 澳门特别行政区 → 澳門特別行政區.

Why this order: finish real-machine regression and engineering guardrails (Windows CI, issue templates) first, then the directly visible preview feature (image rotation), then the larger Chinese localisation work and its international extension; README screenshots/GIF, automated release and the histogram come later.

## P1 — Offline reverse geocoding (GPS → English place names) — implemented in v1.6.2

- ✅ **Location section shows English country / region / city / suburb.** `GeoGeocoder` embeds a compact dataset built by `tools/geonames/build_geo_data.py` (GeoNames cities500 + admin1CodesASCII + countryInfo, CC BY 4.0; a 0.25° country fallback rasterized from Natural Earth 1:50m boundaries, public domain). Within 25 km the most populous place is the city (population + feature code stored per place), and the nearest local place in the same region is the suburb / district (e.g. Mishixiang / Tribeca / Eifuku). In remote areas with nothing within 25 km, the nearest populated place within 150 km still supplies region + approximate city, and the nearest local place in that region as the suburb (e.g. a Canon CR3 photo in rural Yunnan → Yunnan / Jianshui / Guishan); country only beyond that. Lazily loaded on the first GPS photo, no network access. Place names are always English for now; other labels still follow the UI language. Disk cache format version bumped to 4 (geocoding dataset format 2). 30 new unit tests (260 total); CLI verified with a synthetic GPS TIFF in zh / zh-TW / en; real GPS photos still to be confirmed on Windows.
- ⬜ If localisation is wanted later: filter GeoNames `alternateNamesV2` for `zh-Hans` / `zh-Hant` mappings (10–30 MB data pack, weighing size against cold start) or download language packs on demand.

### Caveats: country accuracy of nearest-point reverse geocoding (2026-12-24)

- **How Immich decides (known issue)**: `reverseGeocode()` takes the single nearest `geodata_places` row within 25 km by `earth_distance` and returns that row's country / state / city; the Natural Earth country polygon is only used when there is no place within 25 km. `loadCities500()` filters out PPLX (except Australia) and PPLH. So country attribution within 25 km is the Voronoi cell of the points, not the real border — the Vatican City point `(41.9027, 12.4541)` sits inside Rome and makes photos taken at Prati / Pantheon / Trastevere resolve to Vatican (still true in latest v4.0.1; upstream #16771 / #22325 / #26850 were closed as by-design or duplicate; reported with reproduction and a fix suggestion in [immich-app/immich#34509](https://github.com/immich-app/immich/issues/34509)).
- **Takeaways for this plugin**: the current "most populous place within 25 km is the city" rule avoids Rome photos being captured by Vatican City (Rome 2.3M > Vatican 829), but photos actually taken inside Vatican / San Marino / Monaco and near borders can still be attributed to the wrong country; Hong Kong / Macao / Taiwan are now protected by choosing the city inside the nearest territory when its nearest place is in HK / MO / TW. When adding other regions or improving accuracy, validate against country polygons (Natural Earth 10m) / enclave logic instead of relying on nearest points alone; any point filtering or augmentation must re-check its boundary impact.
- **Immich native point-set localisation**: `tools/geonames/build_immich_geodata.py` builds an Immich-compatible `/build/geodata` folder and zip from the same original sources (keeps the `cities500` point set unchanged, only replaces Chinese names for mainland China / Hong Kong / Macao / Taiwan and maps their country name to 中国); default outputs are `artifacts/immich-geodata-zh/` and `.zip`.

- ✅ **360° panorama viewing (implemented 2026-12-31, pending release)**: integrated QuickLook.Plugin.SphereViewer (MIT) MediaDetector / SpherePanel / TiltTrack / Log and viewer (Photo Sphere Viewer 5.15.1 + three.js 0.185.1, ~1 MB): JPEG with XMP `GPano:ProjectionType=equirectangular` opens as a sphere, Insta360 `.insp`/`.lrv`/`.insv` (`.insv` needs its `.lrv` proxy) dual-fisheye is stitched on the fly with camera IMU horizon levelling; adds Microsoft.Web.WebView2 (same 1.0.3912.50 SDK as QuickLook's HTML viewer); Plugin priority 20 → 30 (above SphereViewer's 10) so no second plugin is needed; package gains `viewer/` + WebView2 runtime DLLs (~9.5 MB total).

## P1 — Align localisation with QuickLook's own localisation system

> ✅ **Implemented 2026-12-29 (v1.9.0)**: plugin ships `Translations.config` with 29 language blocks read via `QuickLook.Common.Helpers.TranslationHelper` with an explicit file path; Core no longer embeds UI text — every string is a `LocKeys` key looked up through an injected `UiLanguage.Get(key)`; `TranslationsConfigTests` checks all 29 blocks, every key non-empty, unknown-locale → en fallback and parent resolution; zh-CN / zh-TW / en are maintained translations; the other 26 languages now have complete machine translations (first pass, native-speaker corrections welcome). CLI accepts any locale (`--lang ja` etc.).

**Current state (v1.2.0 + next build):** the plugin detects the language with `UiLanguageDetector`
(`CurrentUICulture` → `InstalledUICulture` → Win32 `GetUserDefaultUILanguage()`) and selects between hard-coded
strings via `Localized.Pick(language, zh, en)`: `简体中文` (source), `繁體中文` (derived by `ChineseTraditional.cs`)
and `English`; labels and enumerated EXIF values live in `ExifReader.cs`, `PreviewPipeline.cs`, `LibRawDecoder.cs`,
`HeifDecoder.cs`, `Cr3HevcPreview.cs`, `PhotoPreviewPanel.cs`, `UiText.cs`.

**Target state — the same mechanism QuickLook itself uses:**

1. **Ship a plugin `Translations.config`** (same XML schema as `QuickLook/Translations.config` in the host repo):
   ```xml
   <Translations>
     <en>
       <Section_Shooting>Shooting</Section_Shooting>
       ...
     </en>
     <zh-CN>
       <Section_Shooting>拍摄参数</Section_Shooting>
       ...
     </zh-CN>
     ...
   </Translations>
   ```
   Place it next to the plugin DLL inside the `.qlplugin` package and include it in `pack.sh`'s required-file checks.
2. **Read strings through `QuickLook.Common.Helpers.TranslationHelper.Get(id, file, locale, failsafe)`**, passing the
   plugin's own `Translations.config` path (the default `domain` lookup assumes a plugin installed under QuickLook's
   program folder, while user plugins live in `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\...`). This gives the same
   fallback chain as QuickLook: exact locale → parent language → `en` → failsafe.
3. **Cover all 29 QuickLook locale codes** from the host's `Translations.config`
   (`ar, ca, de, el, en, es, fr, he, hi, hu-HU, id-ID, it, ja, ko, mr, nb-NO, nl-NL, pl, pt-BR, pt-PT, ro, ru-RU, sk,
   sv, tr-TR, uk-UA, vi, zh-CN, zh-TW`). First pass can be complete machine translations with `en` as the failsafe;
   native-speaker corrections are welcome. `zh-CN` and `en` stay the maintained source languages.
4. **Make the Core language-agnostic**: replace `UiLanguage` + `Localized.Pick(zh, en)` in `ExifReader`,
   `PreviewPipeline`, `LibRawDecoder`, `HeifDecoder` with a `Func<string, string> localize` (string id → text)
   injected from the plugin; the CLI keeps a small built-in table for `zh`/`en` (or loads the same XML).
5. **Guard rails**: a unit test that parses the plugin `Translations.config` and asserts every key exists in every
   locale block (and that no block is empty), mirroring the QuickLook repository rule that plugins keep a complete set
   of language files; a test that `TranslationHelper.Get` falls back to `en` for an unknown locale.
6. **Regression**: T4 in the [Testing plan](TESTING.md) with 简体中文, English, 日本語 and Deutsch display languages.
7. **Keep the upstream PR #2122 description accurate** once more languages are shipped (UI languages line).

## P1 — Canon CR3 HDR-PQ HEVC previews (parity with lumen-raw) — implemented in v1.2.0

lumen-raw decodes HEVC previews embedded in CR3 files shot with HDR PQ (e.g. EOS R5 Mark II) with FFmpeg and maps
BT.2020 PQ to SDR.

- ✅ `Cr3HevcParser`: scans the first 4 MiB for `PRVW` / `THMB` boxes with an `hvcC` payload; reads the `hvcC`
  parameter-set arrays and the `IMGD` picture NAL units (1–4 byte NAL lengths, optional leading length) and the
  `colr` nclx colour info. Unit tests cover PRVW, THMB, 2-byte lengths, full-range colr and JPEG-preview CR3.
- ✅ libde265 decode via the already-bundled `libde265.dll` (1.0.8): `de265_start_worker_threads` with up to 4
  workers, single-thread retry if worker decoding yields no picture; 8- and 10-bit planes, 4:2:0 / 4:2:2 / 4:4:4.
- ✅ Y'CbCr → sRGB conversion in `HevcColorConverter`: BT.2020/709/601 matrix + range, and BT.2020 **PQ → SDR**
  tonemapping with lumen-raw's formulas (203-nit reference white, highlight roll-off, BT.2020→BT.709 primaries).
  Unit tests compare 9 PQ and SDR cases against reference values derived from lumen-raw's maths.
- ✅ Pipeline: `.cr3` files with an HEVC preview skip LibRaw, get the RAW orientation applied and show the badge
  `CR3 HEVC 预览 · 1620 × 1080 · HDR PQ → SDR · libde265 解码`.
- ⬜ Verify on Windows with a real HDR-PQ CR3 sample (e.g. EOS R5 Mark II HDR mode): orientation, colours (no
  pink/green cast), performance and worker-thread stability; then mark the Canon CR3 row as verified in SUPPORT.
- ⬜ If a real sample shows 4:2:2 / 4:4:4 or a different `colr` layout, adjust the parser/converter (libde265 tops
  out at 10-bit).

## P1 — Multi-core scheduling and large-image performance — implemented in v1.2.0

Goal: decoding a 33–61 MP photo, a large linear DNG or an HEVC CR3 preview must not freeze the window or
monopolise the CPU.

- ✅ libde265 worker threads for CR3 HEVC (`min(ProcessorCount − 1, 4)` workers, single-thread retry).
- ✅ `LinearDngReader`: output rows split across `min(ProcessorCount, outHeight / 64)` workers (for previews with
  ≥ 200 000 pixels), each with its own FileStream and strip cache, writing disjoint rows; parallel rows covered by
  the existing downscale / strip / ColorMatrix1 tests.
- ✅ WPF bitmap decoding moved off the UI thread: `PhotoPreviewPanel.RenderBitmap` (BitmapImage / BitmapDecoder /
  TransformedBitmap, all frozen) runs in the plugin's background Task; the UI thread only assigns `Image.Source`.
- ✅ WIC originals larger than 3840 px on the long edge are decoded straight to 3840 px (`DecodePixelWidth/Height`
  via BitmapImage, with a BitmapDecoder fallback for decoders that reject it).
- ✅ Cancellation: `PreviewPipeline.Build(path, language, CancellationToken)` checks the token between decoding
  stages; QuickLook's fast file switching cancels stale work and the plugin discards stale results before touching
  the UI. Cancellation has a unit test.
- ⬜ Measure on Windows: total time, CPU and memory for 33 MP Alpha 7 V ARW, 61 MP ARW, 200 MP linear DNG and CR3 HEVC;
  tune worker counts (e.g. `de265_set_limit_TID` / fewer linear-DNG workers on low-core laptops) based on the data.
- ⬜ Verify the background frozen-bitmap path in the real QuickLook WPF host (no cross-thread exceptions) and that
  the window stays interactive while a large image decodes.
- ⬜ Consider sizing the preview long edge from the current display resolution / DPI instead of the fixed 3840 px.

## P1 / P2 — Format and metadata depth

- ✅ **LibRaw 202611 snapshot (implemented 2026-12-28; real Windows check pending)**: new `Raw23Decoder` runs at RAW
  pipeline layer 1d for the LibRaw 202611 snapshot's sensor decode, supporting Sony Alpha 7 V compressed RAW 2 / HQ
  (ARW6) and Nikon High Efficiency / High Efficiency★ NEF (tested: Z50 II, Z5 II, Z8). The bridge
  `libraw23/raw23_bridge.dll` is built from the official LibRaw 202611 source (commit `a9a14b1970d1`, version
  `0.23.0-Snapshot202611`) + `tools/raw23/raw23_bridge.cpp` by GitHub Actions `.github/workflows/raw23.yml`
  (Windows runner + MSVC x64, single-threaded, no third-party prebuilt binary). The snapshot returns linear,
  camera-white-balanced 16-bit camera RGB; the plugin applies the camera colour matrix with row normalisation
  (same as LibRaw `cam_xyz_coeff` / lumen-raw) and encodes sRGB. When decoding fails it falls back to the embedded
  JPEG / later LibRaw layers with a note. 12 new tests (301 total); disk cache format version bumped to 8.
  README / SUPPORT list the tested models.
- ✅ **Design / editing project-file previews (preview 4.1.0-beta.1, 2027-01-02; beta.2 adds Lab mode decoding, 16-bit ZIP prediction and `.psdt`; beta.3 refreshes dependencies: MetadataExtractor 2.10.0, CodePages 10.0.16, WebView2 1.0.4443.33, test SDK 18.13 / xunit 2.9.3, GitHub Actions checkout v7 / setup-dotnet v6 / upload-artifact v7; beta.4 adds PSD layer names / opacity (Layers section, Unicode `luni` names) and Flate-compressed XMP metadata in AI files; beta.5 fixes 1-bit Bitmap polarity (set bit = black, verified against psd-tools) and adds 32-bit float ZIP prediction)**: read-only preview of Photoshop `.psd` / `.psb` / `.psdt` (composite decoded: raw / RLE / ZIP, RGB / Grayscale / CMYK / Indexed / Bitmap / Duotone / Lab, 8 / 16 / 32-bit, downscaled while decoding; Multichannel falls back to the embedded JPEG thumbnail; document metadata from header, resources and XMP), Illustrator `.ai` (PDF-compatible: XMP + largest embedded JPEG; vector-only files show document details), Lightroom catalogs `.lrcat` (built-in read-only SQLite parser: catalogue version, photo / folder / collection counts), Krita `.kra` and Sketch `.sketch` (embedded preview image). Project files hide the rating row, histogram and "no EXIF" hints. Disk cache format version bumped to 11; 35 new tests (318 total).
- ⬜ Collect real samples for the unverified brands (Nikon NEF incl. High Efficiency, Fujifilm RAF, Olympus ORF,
  Panasonic RW2, Pentax PEF, Samsung SRW, Leica RWL, Hasselblad 3FR/FFF, Phase One IIQ, Leaf MOS, Mamiya MEF,
  Epson ERF, Minolta RW, Kodak DCR/KDC, Canon CR3) and fix whatever the raw files reveal; mark each row in
  [SUPPORT](SUPPORT.md) as verified.
- ⬜ Confirm Phase One / Leaf upright-preview handling against samples (lumen-raw 2.3.3 fixed this with the same
  `thumb_flip` logic already implemented here).
- ✅ **Embedded ICC colour management (implemented 2026-12-28; real Windows colours to be confirmed)**: Core adds
  `IccProfile` (parses ICC v2/v4 matrix/TRC RGB profiles: `curv` / `para`; detects sRGB-equivalent profiles and
  converts Display P3 / Adobe RGB etc. to sRGB via colourant matrix + tone curves) and `IccExtractor` (JPEG APP2
  `ICC_PROFILE` segments; HEIC/HEIF/AVIF `colr` boxes `prof` / `rICC`). For UI-decoded previews (original files via
  WIC, RAW embedded JPEGs) the pipeline attaches the source ICC bytes in `PreviewResult.SourceIccProfile` and WPF
  converts with `ColorConvertedBitmap` to sRGB before rotation/display (falls back to the unconverted bitmap on
  failure); for libheif pixel output Core converts with `ConvertToSrgb`. When there is no embedded ICC but EXIF
  ColorSpace = Adobe RGB (or Interoperability Index R03), a built-in generated Adobe RGB (1998) ICC profile is used
  (self-built ICC v4, recognised by macOS ColorSync / ExifTool); an embedded ICC always wins over the EXIF tag. The
  panel's Image & file section gains an "ICC profile" row (`Adobe RGB (EXIF tag)` when only EXIF is present) and the
  source badge appends `Display P3 → sRGB` / `Adobe RGB → sRGB`. CLI report gains ICC profile / colour management
  lines; disk cache format version bumped to 7 (old entries rebuilt). 14 new tests (289 total); a real iPhone HEIC
  is detected as Display P3 (`Display P3 → sRGB`), A7 V ARW/JPG (sRGB) are left untouched. Actual colours on Windows
  for iPhone HEIC and Adobe RGB camera JPEGs still need confirmation.
- ✅ **Dark / light theme adaptation (implemented 2026-12-30, pending release)**: new `UiTheme` reads QuickLook's own `AppTheme` setting (0 Auto / 1 Light / 2 Dark) and otherwise the Windows apps theme (`OSThemeHelper.AppsUseDarkTheme`); the 12 palette brushes of `PhotoPreviewPanel` and the `HistogramView` grid/fills/background switch between dark and light (white background, dark text) palettes, following the host theme rather than only the OS.
- ✅ **More metadata (implemented 2026-12-29, v1.11.0)**: `SonyLensIds` (ExifTool Sony/Minolta LensType table, 241 entries) maps the numeric Sony MakerNote Lens ID (0xB027, excluding 65535) to a lens name, used when EXIF `LensModel` is missing, and shows a `Lens ID (Sony)` row in Gear; new **IPTC** section (Title, Headline, Caption, Keywords, By-line, By-line title, Credit, Source, Copyright notice, Date created, Country, Province/State, City) from the IPTC directory (JPEG APP13 etc.); Location adds GPS image direction (`GPSImgDirection`), destination latitude/longitude/bearing/distance, track (`GPSTrack`) and speed (`GPSSpeed`), with true/magnetic north labels and km/h / mph / kn units. 22 new translation keys (273 keys × 29 languages), 4 new tests (311 total).
- ✅ **Star rating from XMP**: `xmp:Rating` (0–5) is read from a Lightroom-style sidecar `.xmp` next to the photo
  (`IMG_0001.xmp` for `IMG_0001.CR3`, or `IMG_0001.CR3.xmp`; the sidecar wins and is used even when the photo
  itself cannot be parsed) or, when no sidecar rating exists, from XMP embedded in the file (JPEG APP1 XMP, DNG /
  CR3 / ARW packets). The panel shows `评分` / `Rating` with ★★☆☆☆ and `n/5` under the file name, the CLI report
  prints it too, and it is stored in the disk cache (format version 2). Broken sidecar files are ignored.
  7 new unit tests (220 total); verified on real Sony ARW + Lightroom sidecars (rating 3 → ★★★☆☆).
- ⬜ HEIC/AVIF: verify 10-bit and grid images with real phone samples; confirm irot/imir transforms with libheif.
- ✅ **HDR HEIC support (implemented 2026-12-30, pending release)**: research on a real iPhone 15 Pro Max HDR HEIC: the primary image is 8-bit SDR HEVC (Display P3 ICC) with a `urn:com:apple:photo:2020:aux:hdrgainmap` auxiliary image and XMP `HDRGainMapHeadroom=5.300947`; libheif 1.12 decodes the primary = the correct SDR rendition (with ICC P3 → sRGB). New `HdrHeic`: parses Apple gain-map metadata (Headroom / Version / aux type) and tone-maps PQ (16) / HLG (18) primary images to SDR (BT.2408 203-nit reference white + highlight roll-off, BT.2020 → sRGB; `HeifDecoder` detects the transfer via libheif `nclx` and calls it); the panel's Image & file section gains an `HDR metadata` row (e.g. `HDR gain map · 5.301× headroom`) and HEIC badges append `HDR PQ → SDR` / `HDR HLG → SDR` / `HDR gain map 5.3× · SDR`; 6 new tests (317 total); disk cache format 10. Real iPhone HDR HEIC metadata confirmed; rendering through the Windows libheif path still to be verified on Windows.
- ⬜ **Reverse-geocoding border accuracy (next)**: add country-border polygon validation (Natural Earth 10m) with
  enclave/border handling instead of relying only on the nearest place (Vatican, San Marino, Monaco, Zhuhai/Macau,
  Shenzhen/Hong Kong, ...), with unit tests and a new dataset version.
- ⬜ GoPro GPR / Sigma X3F / ARRI RAW remain unsupported unless a reliable decoder path is found (same as lumen-raw).

## P1 / P2 — Performance and caching — implemented in v1.2.8

- ✅ **In-memory LRU preview cache** (`PreviewCache.Shared`, process-wide — QuickLook creates a new plugin instance
  per preview): up to 10,000 entries / 2 GB safety cap (no practical limit — bigger cameras go with bigger
  machines) of `PreviewResult` (EXIF metadata + embedded JPEG bytes or RGB pixels),
  keyed by absolute path + file length + last-write time + UI language, least-recently-used eviction;
  `PreviewPipeline.BuildCached` serves it and skips EXIF parsing, container parsing and decoding on a hit.
- ✅ **Decoded-bitmap cache** (`RenderCache`, ≤ 512 entries / 4 GB safety cap, weighted 4 bytes per pixel): recent frozen
  preview bitmaps are reused, so flipping back to a cached photo also skips JPEG / WIC decoding. (Bitmaps are the
  current preview decode, long edge ≤ 3840 px.)
- ✅ **Prefetch neighbours** (`PreviewPrefetcher`): after the current photo is ready, a background task builds and
  renders the two next and two previous photos of the same folder (Explorer-style natural name order via
  `StrCmpLogicalW`, closest first: next 1, previous 1, next 2, previous 2) into the memory, disk and bitmap caches;
  it shares the preview's `CancellationToken` and stops as soon as the user moves on. Folder listings are cached for
  8 directories.
- ✅ **Persistent disk cache** (`PreviewDiskCache.Shared`): `%LocalAppData%\pooi.moe\QuickLook\
  PhotoProCache\*.qlpc`, 20 GB safety cap (oldest-first eviction via last-write time only when exceeded), entries keyed like the
  memory cache and hashed to file names, atomic temp-file write, versioned binary format, corrupt entries deleted
  and treated as misses; every I/O error is swallowed. Makes photos instant after a QuickLook restart, especially on
  slow NAS / cloud folders.
- Benchmarks (macOS, Synology CloudStorage): CR3 563 ms cold → 0 ms memory hit / 2 ms disk hit; ARW 23 ms → 0 / 1 ms;
  JPEG 20 ms → 0 / 0 ms. Caching unit tests: LRU order, byte budget, language separation, key invalidation, disk
  round-trip, disk eviction, corrupt entries, `BuildCached` memory → disk → rebuild flow.

## P2 — Engineering and community

### Dependency goal: every dependency updated monthly (since 2026-12-29)

- ✅ **Scheduled check**: `.github/workflows/monthly-deps.yml` runs on the 1st of every month (UTC), lists outdated NuGet packages and compares LibRaw upstream `master` against the pinned `LIBRAW_COMMIT` in `raw23.yml`, and creates/updates an issue "月度依赖更新 YYYY-MM" with a checklist; `.github/dependabot.yml` opens monthly NuGet and GitHub Actions PRs.
- Monthly checklist: (1) review and merge Dependabot PRs / upgrade outdated NuGet packages; (2) if LibRaw has a newer monthly snapshot, update `LIBRAW_COMMIT`, run `build-raw23`, and replace `native/raw23/`; (3) check native runtimes `Sdcb.LibRaw.runtime.win64`, `FileOnQ.Imaging.Heif` (libheif / libde265 / dav1d) and the .NET SDK / QuickLook.Common; (4) `dotnet test` + `pack.sh` pass; (5) when something changed, release with `tools/release.py` and update docs.

- ✅ Add a `SHA256SUMS.txt` asset (and checksums in release notes) to every release, like lumen-raw does (started with v1.2.11).
- ⬜ Trim the package: review the ~80 `netstandard` facade DLLs copied into the package and keep only what
  .NET Framework 4.6.2 actually needs.
- ✅ Build the "All EXIF tags" rows only when the section is first expanded (v1.6.3; rows are no longer created up front at panel build time).
- ✅ Upstream listing: README plugin-catalog link PR [QL-Win/QuickLook#2120](https://github.com/QL-Win/QuickLook/pull/2120)
  merged (2026-12-20); Photo Pro added to the wiki
  [Available Plugins](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins) (2026-12-21, wiki commit `7072c4f`);
  PR [#2122](https://github.com/QL-Win/QuickLook/pull/2122) and Issue [#2123](https://github.com/QL-Win/QuickLook/issues/2123)
  were closed by the maintainers because the plugin list is not maintained in the main repo.

## Non-goals

- Editing, developing, exporting or batch conversion — this is a Quick Look preview + EXIF viewer only (the one write is saving a star rating to an XMP sidecar).
- Replacing QuickLook's built-in plugins for non-photo formats.
