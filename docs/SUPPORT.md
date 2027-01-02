# Support Matrix · Photo Pro

**English** | [简体中文](SUPPORT.zh-CN.md)

Status: v1.15.0 (2026-12-23). This document is the single reference for what the plugin supports, how each
format is handled, and what it does not support. See also [Testing plan](TESTING.md) and [Roadmap](ROADMAP.md).

## 1. Scope

A QuickLook viewer plugin (Windows, .NET Framework 4.6.2, `IViewer`, priority 20) that takes over photo formats
and shows:

1. a fast preview of the photo / camera RAW (embedded camera JPEG first), and
2. a complete EXIF panel next to it.

It is read-only preview software — it does not edit or export photos. Non-photo formats (documents, archives,
video, SVG/PSD, …) are left to QuickLook's built-in plugins.

## 2. Platform & host

| Item | Supported | Notes |
| --- | --- | --- |
| OS | Windows 10 / 11 **x64, x86, ARM64** | Native libraries ship for all three architectures; an architecture without matching binaries falls back to embedded JPEG / WIC |
| Host | QuickLook 4.6.0 | Built against `QuickLook.Common` 4.6.0; earlier 4.x untested |
| Runtime | .NET Framework 4.6.2+ | Windows 10/11 ship 4.8 |
| VC++ runtime | Microsoft Visual C++ 2015–2022 runtime matching the process architecture (x64 / x86 / ARM64) recommended | Needed only by the LibRaw / libheif native DLLs |
| Package | `.qlplugin` (zip with `QuickLook.Plugin.Metadata.config`), ~3.8 MB | Double-click to install, or extract the `.zip` manually |
| UI languages | 29 language blocks in the shipped `Translations.config` (same set as QuickLook); English / 简体中文 / 繁體中文 translated, other 26 languages machine-translated (first pass); read via QuickLook.Common `TranslationHelper` with the plugin's own file path; fallback exact → parent → en → key; Chinese Windows fallback via `InstalledUICulture` / `GetUserDefaultUILanguage()` |

## 3. Camera RAW formats

Preview pipeline for RAW (same order for every RAW file):

| Layer | What it does | Files it normally serves |
| --- | --- | --- |
| 1 | Embedded JPEG read directly from the container: TIFF IFD chain `0x0201/0x0202` (JpgFromRaw / PreviewImage) and `0x0111/0x0117` JPEG strips (Compression 6/7); Fujifilm RAF header (JPEG offset at byte 84, length at 88); Canon CR3 `PRVW` box inside the CRX container when its payload is a JPEG (`FF D8 …`). Largest JPEG wins by pixel area. | Sony ARW/SR2/SRF, Canon CR2, **Canon CR3 with a JPEG preview (any model)**, Nikon NEF/NRW, Pentax PEF, Samsung SRW, Leica RWL, Hasselblad 3FR/FFF, Epson ERF, Kodak DCR/KDC, DNG, Fujifilm RAF |
| 1b | Built-in `LinearDngReader`: uncompressed 16-bit RGB / LinearRaw DNG (3 × 16-bit samples, Predictor 1/2, strips), linear → sRGB transfer curve, `ColorMatrix1` primaries → sRGB when not sRGB. Output rows are decoded in parallel across cores. | LUMEN RAW exported linear DNGs, other linear RGB DNG exports |
| 1c | `Cr3HevcPreview`: for `.cr3`, parse the `PRVW` / `THMB` box (`hvcC` + `IMGD` + `colr`), decode the HEVC stream with the bundled `libde265` (worker threads up to 4), convert planar Y'CbCr → sRGB; BT.2020 **HDR PQ → SDR** tonemapping follows lumen-raw (`previews.py`) | Canon CR3 shot with HDR PQ (e.g. EOS R5 Mark II HDR mode) |
| 1d | `Raw23Decoder`: half-size sensor decode through the bundled **LibRaw 202611 snapshot** bridge `raw23_bridge.dll` (built from the official LibRaw 202611 source, see `tools/raw23/`), linear camera RGB → sRGB via the camera matrix; accepts only ARW6 (`sony_arw6_load_raw`) and Nikon High Efficiency (`nikon_he_load_raw`); falls back to the embedded JPEG / later layers with a note when it cannot decode | Sony Alpha 7 V compressed RAW 2 / HQ (ARW6); Nikon High Efficiency / High Efficiency★ NEF (tested: Z50 II, Z5 II, Z8) |
| 2 | LibRaw 0.21.1 (`Sdcb.LibRaw`) embedded thumbnail (`ExportThumbnail`, largest of indexes 0–3) | Canon CR3 / CRW, Olympus ORF, Panasonic RW2, Minolta MRW, Phase One IIQ, Leaf MOS, Mamiya MEF, any RAW without a standard TIFF preview |
| 3 | LibRaw half-size sensor decode (camera white balance, 8-bit sRGB) | RAW files with no usable embedded preview |
| 4 | Windows WIC on the original file | When the Microsoft Raw Image Extension is installed, or TIFF-readable RAW containers |

Orientation: preview's own EXIF orientation wins; otherwise the RAW's orientation is applied, unless the preview
shape already matches the upright picture (same rules as lumen-raw `thumb_flip` / `already_upright`).

Colour management: an embedded ICC profile wins (JPEG APP2 `ICC_PROFILE` segments; HEIC/HEIF/AVIF `colr`
boxes `prof` / `rICC`); without one, EXIF ColorSpace = Adobe RGB (or Interoperability Index = R03) selects a
generated built-in Adobe RGB (1998) ICC v4. ICC v2/v4 matrix/TRC RGB profiles (`curv` / `para`) are supported,
sRGB-equivalent profiles are skipped, LUT-based (A2B) profiles are left unconverted for now. Visible previews are
converted to sRGB: WPF `ColorConvertedBitmap` for UI-decoded previews (original files via WIC, RAW embedded
JPEGs) and Core conversion for libheif pixels; the source badge appends `Display P3 → sRGB` / `Adobe RGB → sRGB`.

| Brand | Extensions | Primary preview path | Status |
| --- | --- | --- | --- |
| **Sony** | `.arw` `.sr2` `.srf` | Embedded JPEG (JpgFromRaw / PreviewImage) → LibRaw 202611 snapshot (ARW6) → LibRaw 0.21 → WIC | ✅ **Verified on real Alpha 7 V / ILCE-7M5 files**: 14-bit, `Sony Lossless Compressed RAW 2`, JpgFromRaw 7008 × 4672. Lossy `Compressed RAW 2` (ARW 6.0) opens from the full-size embedded JPEG, and the LibRaw 202611 snapshot decodes the ARW6 sensor data (compressed RAW 2 / HQ) when the embedded preview is unavailable. Other Sony bodies use the same path — not individually verified. |
| **Canon** | `.cr2` `.cr3` `.crw` | CR2: TIFF JPEG strip → LibRaw. CR3: JPEG `PRVW` box extracted directly → HEVC preview via libde265 when present → else LibRaw thumbnail → half-size decode. CRW: LibRaw | ✅ CR2 verified on a real CR2 file (5184 × 3456, Orientation 6; also verified on Windows in v1.2.1). ✅ CR3 JPEG `PRVW` verified on a real CR3 file (32.3 MP, 1620 × 1080 preview, Orientation 8). ✅ CR3 HEVC HDR-PQ decode implemented and covered by unit tests (box parser, PQ→SDR reference values); awaiting a real HDR-PQ CR3 sample for verification. |
| **Nikon** | `.nef` `.nrw` | Embedded JPEG → LibRaw 202611 snapshot (High Efficiency / High Efficiency★) → LibRaw 0.21 → WIC | High Efficiency / High Efficiency★ NEFs are decoded from sensor data by the LibRaw 202611 snapshot and converted to sRGB; **tested on the Z50 II, Z5 II and Z8**. When decoding fails the full-size embedded JPEG is used with a note. Other models not individually verified yet. |
| **Fujifilm** | `.raf` | RAF header embedded JPEG → LibRaw | Includes X-Trans models (same embedded JPEG path). Not individually verified yet. |
| **Panasonic** | `.rw2` `.raw` | LibRaw thumbnail → half-size decode → WIC | Previews live in Panasonic maker notes, handled by LibRaw. Not individually verified yet. |
| **Olympus / OM System** | `.orf` | LibRaw thumbnail → half-size decode → WIC | ORF magic (`IIRO`/`IIRS`/`MMOR`) recognised by the router and TIFF reader. Not individually verified yet. |
| **Pentax** | `.pef` | Embedded JPEG → LibRaw → WIC | Not individually verified yet. |
| **Samsung** | `.srw` | Embedded JPEG → LibRaw → WIC | Not individually verified yet. |
| **Leica** | `.rwl` `.dng` | DNG path (embedded JPEG → linear DNG reader → LibRaw) | Not individually verified yet. |
| **Hasselblad** | `.3fr` `.fff` | Embedded JPEG if present → LibRaw → WIC | Not individually verified yet. |
| **Phase One / Leaf / Mamiya** | `.iiq` `.mos` `.mef` | Embedded JPEG if present → LibRaw → WIC | Not individually verified yet. |
| **Epson** | `.erf` | Embedded JPEG → LibRaw → WIC | Not individually verified yet. |
| **Minolta** | `.mrw` | LibRaw thumbnail → half-size decode → WIC | Not individually verified yet. |
| **Kodak** | `.dcr` `.kdc` | Embedded JPEG → LibRaw → WIC | Not individually verified yet. |
| **DNG** (Adobe, Apple, phones, LUMEN RAW, …) | `.dng` | Embedded JPEG → 16-bit linear DNG reader → LibRaw → WIC | ✅ Real iPhone DNG verified (4032 × 3024, Orientation 6). ✅ 16-bit linear DNG covered by unit tests. |

Extension set is identical to lumen-raw's RAW list (`arw sr2 srf crw cr2 cr3 nef nrw raf rw2 raw orf pef srw rwl
3fr fff iiq mos mef erf mrw dcr kdc dng`).

## 4. Standard image formats

| Format | Extensions | Decoder | EXIF panel |
| --- | --- | --- | --- |
| JPEG | `.jpg` `.jpeg` `.jpe` `.jfif` | Windows WIC (original file) | ✅ |
| PNG | `.png` | Windows WIC | ✅ |
| TIFF (incl. 16-bit) | `.tif` `.tiff` | Windows WIC | ✅ |
| BMP | `.bmp` | Windows WIC | ✅ |
| GIF (first frame only) | `.gif` | Windows WIC | ✅ |
| WebP | `.webp` | Windows WIC (WebP Image Extension) | ✅ |
| HEIC / HEIF | `.heic` `.heif` `.hif` | Bundled libheif (libde265) → Windows WIC; HDR: PQ/HLG primary → SDR tone mapping, Apple HDR gain map shows the SDR base and reports HDR metadata | ✅ (EXIF and Apple HDR gain map metadata verified on a real HEIC) |
| AVIF | `.avif` | Bundled libheif + dav1d → Windows WIC | ✅ |
| Extensionless photo files | — | Magic-number sniffing (JPEG/PNG/TIFF/ORF/RW2/RAF/HEIF/AVIF/CR3/WebP) | ✅ |

- **360° panoramas**: XMP GPano equirectangular JPG/JPEG and Insta360 `.insp` / `.lrv` / `.insv` (with its `.lrv` proxy) are shown as an interactive sphere via WebView2 + Photo Sphere Viewer / three.js (camera motion data keeps the horizon level).

### Design project files (read-only, preview 4.1.0-beta.5)

| Format | Extensions | Preview | Document panel |
| --- | --- | --- | --- |
| Photoshop | `.psd` `.psb` `.psdt` | Flattened composite decoded to RGB (raw / PackBits RLE / ZIP incl. 16- and 32-bit prediction; RGB, Grayscale, CMYK, Indexed, Bitmap (set bit = black), Duotone, Lab; 8 / 16 / 32-bit; downscaled to 3840 px while decoding). Multichannel files fall back to the embedded JPEG thumbnail (resource 1036). | Colour mode, bit depth, channels, layer count, resolution (DPI), dimensions, ICC profile, XMP title / author / copyright / software / created / modified; Layers section lists up to 50 layer names (Unicode `luni` names, opacity when below 100%, group dividers skipped) |
| Illustrator | `.ai` (PDF-compatible) | Largest embedded JPEG image (DCTDecode XObject); vector-only files show document details only (XMP read from plain or Flate-compressed metadata streams) | Dimensions, format, file size, XMP software (Creative Cloud version), title / author / copyright / dates |
| Lightroom catalog | `.lrcat` (SQLite) | No picture — summary note only | Catalogue version, photos, folders, collections, format, file size |
| Krita | `.kra` | `mergedimage.png` (or `preview.png`) | Dimensions, layers, format, file size, Krita version |
| Sketch | `.sketch` | `previews/preview.png` | Dimensions, format, file size, Sketch version |

- Project files are strictly read-only; the photo cache format version is 11.
- Project previews hide the rating row, histogram, shooting chips and the "no EXIF shooting data" hint; the panel lists only document details.

## 5. EXIF panel content

- **Chips**: shutter speed, aperture, ISO, focal length, exposure compensation.
- **Shooting**: exposure program, exposure mode, metering mode, flash, white balance / light source, 35 mm
  equivalent, max aperture, brightness (APEX), shutter speed (APEX), aperture (APEX), digital zoom, scene capture
  type, custom rendered, contrast / saturation / sharpness.
- **Gear**: camera make & model, lens, lens make/specification/serial, body serial, camera owner.
- **Image & file**: pixel dimensions (MP), bit depth, Sony RAW compression type, colour space, ICC profile
  (`Adobe RGB (EXIF tag)` when only the EXIF tag is present), orientation, software / firmware, file format,
  file size, EXIF version.
- **Time**: date taken (with sub-seconds and UTC offset), date digitized, EXIF date modified, time zone.
- **Location**: country, region, city and suburb resolved offline from the GPS coordinates (see below): English in
  English UI; **Chinese** in Simplified / Traditional Chinese UI for mainland China and Hong Kong / Macao / Taiwan
  (Taiwan = 台湾省 / 台灣省, Hong Kong = 香港特别行政区 / 香港特別行政區, Macao = 澳门特别行政区 / 澳門特別行政區,
  all under 中国). For all other countries the country and admin1 region are Chinese too, while city and suburb names
  intentionally stay in English (literal translations often differ from names locals, tourists and the Chinese-language
  internet actually use, e.g. Auckland City, Mission Bay). Latitude, longitude, altitude when GPS is present.
- **Author & copyright**: artist, copyright, image description, user comment.
- **IPTC** (when an IPTC directory is present, e.g. JPEG APP13): title, headline, caption, keywords, by-line, by-line title, credit, source, copyright notice, date created, country, province/state, city.
- **GPS direction / destination** (when GPS data is present): image direction (`GPSImgDirection`, labelled true/magnetic north), destination latitude / longitude, destination bearing (`GPSDestBearing`), destination distance, track (`GPSTrack`), speed (`GPSSpeed`, km/h / mph / kn).
- **Sony Lens ID**: `SonyLensIds` maps the numeric MakerNote Lens ID (0xB027, excluding 65535) to a lens name (ExifTool Sony/Minolta LensType table); used as the lens only when `LensModel` is missing, and shown as `Lens ID (Sony)` in Gear.
- **All EXIF tags (N)**: every directory/tag MetadataExtractor reports (including Sony maker notes, GPS, file
  metadata).
- **Histogram**: shown in the EXIF panel **below the camera & lens lines**, sampled from the preview bitmap;
  toggled with `H` or the top-right `Histogram (H)` button. The button at the histogram's top-right switches between
  `RGB` (RGB + luminance) and `White` (luminance only). Off by default; visibility and color mode are remembered
  through QuickLook settings.
- Enum labels (exposure program, metering, flash, white balance, …) are localised in the UI language; resolved
  place names are Chinese in Chinese UI for every country / admin1 region, plus city / suburb for mainland China and
  Hong Kong / Macao / Taiwan; other countries keep their English city / suburb names.
- **Reverse geocoding**: uses an embedded dataset (no network access). Within 25 km, the most populous populated
  place from GeoNames `cities500` is the city (with its admin1 region and country), and the nearest local place in the
  same region is the suburb / district / neighbourhood (e.g. `Mishixiang` for Hangzhou, `Tribeca` for New York,
  `Eifuku` for Tokyo). In remote areas with nothing within 25 km, the nearest populated place within 150 km still
  supplies the admin1 region and an approximate city, plus the nearest local place in that region as the suburb (e.g.
  `Yunnan / Jianshui / Guishan`); beyond that, a 0.25° Natural Earth country raster supplies the country alone.
  Chinese names are generated from the original GeoNames data (country / admin1 names from alternateNamesV2,
  mainland China and Hong Kong / Macao / Taiwan city names from cities500 embedded Chinese aliases and the official
  province table, OpenCC Traditional conversion); the point set is unchanged.
  When the nearest place is in Hong Kong / Macao / Taiwan, the city is chosen inside that territory. The dataset is
  lazily decompressed on the first GPS lookup. Sources: [GeoNames](https://www.geonames.org/) (CC BY 4.0) and Natural Earth (public domain);
  rebuild with `tools/geonames/build_geo_data.py` (see `THIRD-PARTY-NOTICES.md`).

## 6. QuickLook host features not covered

- The plugin only claims photo/RAW extensions and files without an extension whose magic number is a photo.
- SVG, PSD, HDR, EXR, JPEG 2000, JXL, JXR, DICOM, animated GIF/WebP/APNG remain with QuickLook's built-in
  ImageViewer or other plugins.
- QuickLook's document/archive/video/audio previews are unaffected.

## 7. Not supported (known limitations)

| Item | Status / workaround |
| --- | --- |
| Sigma X3F, GoPro GPR, ARRI RAW | Not supported (same three as lumen-raw) |
| Canon CR3 HDR-PQ HEVC previews | Decoded with the bundled libde265 (worker threads) and tonemapped PQ → SDR; unit-tested with synthetic bitstreams, waiting for a real HDR-PQ CR3 sample to confirm |
| RAW on an architecture without native DLLs | LibRaw / libheif / libde265 ship for x64, x86 and ARM64; otherwise embedded-JPEG previews still work, LibRaw-only formats and CR3 HEVC may not preview |
| Animated GIF / WebP / HEIC sequences | First frame only (still photos are the focus) |
| WebP | Needs the Windows WIC WebP codec |
| Preview resolution | Display decode is capped at a 3840 px long edge (preview only; EXIF is unaffected) |
| Missing VC++ 2015–2022 x64 runtime | LibRaw / libheif / libde265 paths fail with a message in the panel; embedded-JPEG paths still work |
| Reverse-geocoding country accuracy | Country and region come from the nearest populated place / population rule within 25 km, not from real borders: enclaves and tiny countries (Vatican, San Marino, Monaco) and border areas can be attributed to the wrong country (e.g. the Vatican City point turns some Rome photos into Vatican); see the roadmap notes and Immich upstream issue #34509 |
| UI languages | 29 language blocks in the shipped `Translations.config` (English / 简体中文 / 繁體中文 translated, other 26 languages machine-translated (first pass)); read via QuickLook.Common `TranslationHelper` with explicit plugin path; fallback exact → parent → en → key |
| Export / image editing | Out of scope — preview only; the only thing written is the star rating, saved to an `.xmp` sidecar next to the photo |
| Design project files | Read-only preview for `.psd` / `.psb` / `.psdt`, PDF-compatible `.ai`, `.lrcat`, `.kra`, `.sketch`. Not supported: SVG, GIMP `.xcf`, Affinity `.afphoto`, InDesign `.indd`, Clip Studio `.clip`, Procreate, `.lrprev` preview caches, legacy EPS-based `.ai`; vector-only `.ai` files show document details without a picture |

## 8. Performance and multi-core scheduling

| Mechanism | Where | Detail |
| --- | --- | --- |
| HEVC decoding | `Cr3HevcPreview.TryDecode` | `de265_start_worker_threads` with `min(ProcessorCount − 1, 4)` workers (at most 4); retries single-threaded if the worker-thread pass yields no picture |
| 16-bit linear DNG | `LinearDngReader` | Output rows are split across `min(ProcessorCount, outHeight / 64)` workers when the preview has ≥ 200 000 pixels; each worker owns a FileStream and strip cache and writes disjoint rows |
| UI responsiveness | `Plugin.View` / `PhotoPreviewPanel.RenderBitmap` | EXIF, container parsing, LibRaw / libheif / libde265 decoding and WPF bitmap decoding (BitmapImage / BitmapDecoder / TransformedBitmap, frozen) all run in one background Task; the UI thread only assigns the frozen bitmap |
| Very large images | `RenderBitmap` / embedded-JPEG path | Display decode is capped at a 3840 px long edge (JPEG `DecodePixelWidth/Height`, WIC originals via BitmapImage with fallback, linear-DNG output generated at ≤ 3840 px); EXIF reading is unaffected |
| Fast file switching | `PreviewPipeline.Build(..., CancellationToken)` | QuickLook cancels the previous preview's token; the pipeline checks it between decoding stages and the plugin discards stale results before touching the UI |
| Native library loading | decoders | LibRaw / libheif / libde265 load lazily on first use, never during QuickLook startup |
