# QuickLook Photo EXIF Preview

**English** | [简体中文](README.zh-CN.md)

A photo preview plugin for [QuickLook](https://github.com/QL-Win/QuickLook) on Windows: **press Space to preview a photo — including camera RAW files — and read its complete EXIF data in a side panel.**

[![Release](https://img.shields.io/github/v/release/Chenghao999/quicklook-photo-exif-preview)](https://github.com/Chenghao999/quicklook-photo-exif-preview/releases)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

## Documentation

- [Supported formats & capabilities](docs/SUPPORT.md) — full support matrix, RAW pipeline, EXIF fields, platform requirements, limitations
- [Testing plan](docs/TESTING.md) — what is verified today, the Windows test matrix, localisation checks and the release regression checklist
- [Roadmap](docs/ROADMAP.md) — what to change next, including aligning the plugin with QuickLook's own `Translations.config` localisation

---

## About the author

I am a photography enthusiast, and my camera is the **Sony Alpha 7 V (ILCE-7M5)** — the body I shoot with every day. Because of that, the Alpha 7 V is the one camera model I can guarantee works 100%: every release is tested against real Alpha 7 V ARW files, and the full shooting workflow — preview, panel, rating, caching, flipping through a folder — is something I use myself.

My own need is simple: browse photos in Explorer, tap Space and look at them quickly. Windows and QuickLook do not natively support camera RAW preview, and checking a photo's shooting information one photo at a time is a chore — you either open an editing app or dig through the file properties in Explorer. QuickLook's built-in Image Viewer only draws the picture as well: shutter speed, aperture, ISO and lens are nowhere to be seen, and ARW files from new bodies like the Alpha 7 V are not handled well (small thumbnail, wrong picture size, or the file does not open at all). None of this fits the "press Space and take a quick look" habit.

So I built this plugin for that exact habit: **press Space to preview a photo or camera RAW file, with the key shooting parameters and the complete EXIF data in a panel on the right** — everything you need without leaving Explorer or opening an editor. Besides the image itself, the panel lets you check at a glance:

- **Key parameters**: 35 mm equivalent focal length + aperture, shutter speed + ISO (fixed 2 × 2 cards at the top);
- **Shooting**: exposure compensation, exposure program / mode, metering mode, flash, white balance, focal length, max aperture, contrast / saturation / sharpness, and more;
- **Gear**: camera, lens, lens specification, lens / body serial number;
- **Image & file**: dimensions, bit depth, RAW compression type, colour space, orientation, firmware, file format and size;
- **Time, location and credits**: date taken / digitized / modified and time zone; GPS latitude, longitude and altitude when present; author, copyright, description and user comment;
- **Star rating**: XMP `xmp:Rating` from a Lightroom-style `.xmp` sidecar or XMP embedded in the file — shown in the panel and the photo's corner, and editable with `Ctrl` + `0`–`5` or a click on a star; changes are saved to the `.xmp` sidecar;
- **All EXIF tags**: an expandable dump of every tag the file contains.

Sony ARW and RAW files from other brands all go through the same preview pipeline (see [Supported formats](#supported-formats)). I made this plugin for myself first, and I hope it helps everyone who shares the same need — quick, no-fuss photo preview and shooting-info checks right inside QuickLook.

**Contributions are very welcome!** If you share the same need, you can help by sharing photo samples (RAW / HEIC / JPEG from other cameras and brands), extending the plugin to more formats, suggesting ways to make it more useful, or joining in to improve it together — please open an issue or a pull request. More photography enthusiasts are always welcome!

## Features

- **One-key preview**: Press Space on a photo in Explorer to preview it instantly — JPEG, PNG, TIFF, BMP, GIF, WebP, HEIC/HEIF, AVIF, and camera RAW from Sony, Canon, Nikon, Fujifilm, Panasonic, Olympus/OM System, Pentax, Samsung, Leica, Hasselblad, Phase One/Leaf/Mamiya, Epson, Minolta, Kodak and DNG.
- **Full EXIF panel**: A side panel shows the key parameters first (35 mm equivalent focal length, aperture, shutter speed, ISO), then grouped sections for shooting settings, gear, image & file, time, GPS location, author & copyright, and every EXIF tag.
- **Star rating — view and edit**: Shows the photo's XMP star rating (0–5) from a Lightroom-style `.xmp` sidecar or XMP embedded in the file in the panel and the photo's top-left corner; press `Ctrl` + `0`–`5` or click a star to set it and the rating is saved to the `.xmp` sidecar next to the photo (the photo itself is never modified).
- **Sony Alpha 7 V (ILCE-7M5) ARW**: Reads the camera's full-size embedded JPEG (7008 × 4672) directly from the ARW container, so 14-bit *Lossless Compressed RAW 2* and *Compressed RAW 2* files open instantly without waiting for sensor decoding or a LibRaw update.
- **Broad RAW support**: Other cameras go through the same layered pipeline — embedded JPEG first, then LibRaw, then Windows WIC — including Canon CR3 JPEG/HEVC (HDR PQ) previews and 16-bit linear DNG exports.
- **Correct orientation and no extra codecs**: Applies full EXIF Orientation 1–8 (rotations and mirrors), and decodes HEIC/HEIF/AVIF with a bundled libheif, falling back to Windows codecs.
- **Fast flipping**: Recently viewed photos, decoded bitmaps and a disk cache are kept, and the two previous / two next photos in the folder are prefetched in the background, so arrow-key browsing feels instant.
- **Handy controls**: Press `I` to hide or show the panel, `1` or Ctrl + mouse wheel to zoom, drag to pan when zoomed, and pin the window on top so it stays in front while you work.
- **Three languages**: The interface follows the Windows display language in English, 简体中文 and 繁體中文.

## Supported formats

### Preview strategy for RAW files

Every RAW file goes through the same layered pipeline, modelled after [lumen-raw](https://github.com/hety0211/lumen-raw):

| Layer | What it does | Typical files |
| --- | --- | --- |
| 1 | Parse the container directly for the **largest embedded JPEG**: TIFF IFD chain tags `0x0201/0x0202` (JpegFromRaw / PreviewImage) and `0x0111/0x0117` JPEG strips (Compression 6/7); Fujifilm RAF header (JPEG offset at byte 84, length at 88) | Sony ARW, Canon CR2, Nikon NEF/NRW, Pentax PEF, Samsung SRW, Leica RWL, Hasselblad 3FR/FFF, Epson ERF, Kodak DCR/KDC, DNG, Fujifilm RAF |
| 1b | Built-in **16-bit linear RGB DNG** reader (uncompressed, 3 × 16-bit samples, Photometric LinearRaw 34892 or RGB 2) | LUMEN RAW exports, other linear DNG exports |
| 1c | **CR3 HEVC preview** for `.cr3`: parse the `PRVW` / `THMB` box (`hvcC` + `IMGD` + `colr`), build NAL units, decode with the bundled **libde265** (worker threads), tonemap BT.2020 **HDR PQ → SDR** like lumen-raw's `previews.py` | Canon CR3 HDR-PQ files (e.g. EOS R5 Mark II HDR mode) |
| 2 | **LibRaw 0.21.1** (`Sdcb.LibRaw`) embedded thumbnail (`ExportThumbnail`) | Canon CR3 (JPEG preview), CRW, Olympus ORF, Panasonic RW2, Minolta MRW, Phase One IIQ, Leaf MOS, Mamiya MEF, and any RAW without a standard TIFF preview |
| 3 | **LibRaw** half-size sensor decode with camera white balance (8-bit sRGB) | RAW files with no usable embedded preview |
| 4 | Windows **WIC** decodes the original file (e.g. when the Microsoft Raw Image Extension is installed, or for TIFF-readable raw containers) | Last-resort fallback |

The orientation rules mirror lumen-raw's `thumb_flip` / `already_upright`: the embedded JPEG's own EXIF orientation wins; otherwise the RAW's orientation is applied, unless the preview's shape already matches the upright picture (some cameras store the preview upright while tagging the RAW as rotated).

### Camera RAW formats by brand

| Brand | Extensions | Preview source | Verification / notes |
| --- | --- | --- | --- |
| **Sony** | `.arw` `.sr2` `.srf` | Embedded JPEG (JpgFromRaw / PreviewImage) → LibRaw → WIC | ✅ **Alpha 7 V / ILCE-7M5 verified** on real files: 14-bit, `Sony Lossless Compressed RAW 2`, JpgFromRaw 7008 × 4672. Lossy `Compressed RAW 2` (ARW 6.0) uses the same full-size embedded JPEG path (no LibRaw needed). Other Sony bodies follow the same path. |
| **Canon** | `.cr2` `.cr3` `.crw` | CR2: JPEG strip in IFD0 → LibRaw. CR3: HEVC preview (when present) via libde265; otherwise LibRaw thumbnail → half-size sensor decode. CRW: LibRaw | ✅ CR2 verified on a real CR2 file (5184 × 3456, Orientation 6). ✅ CR3 HEVC HDR-PQ preview decode implemented (box parser + libde265 + PQ→SDR covered by unit tests); still needs verification with a real HDR-PQ CR3 sample. |
| **Nikon** | `.nef` `.nrw` | Embedded JPEG → LibRaw → WIC | High Efficiency / High Efficiency★ NEFs (Z 8, Z 9, Z 50 II, Z 5 II) open from the full-size embedded JPEG even though LibRaw cannot decode their sensor data (same fallback as lumen-raw). |
| **Fujifilm** | `.raf` | RAF header embedded JPEG → LibRaw | X-Trans models use the same embedded JPEG path. |
| **Panasonic** | `.rw2` `.raw` | LibRaw thumbnail → half-size sensor decode → WIC | Previews are stored in Panasonic maker notes, so LibRaw handles them. |
| **Olympus / OM System** | `.orf` | LibRaw thumbnail → half-size sensor decode → WIC | ORF magic (`IIRO`/`IIRS`/`MMOR`) is recognised by the extension router and the TIFF reader. |
| **Pentax** | `.pef` | Embedded JPEG → LibRaw → WIC | |
| **Samsung** | `.srw` | Embedded JPEG → LibRaw → WIC | |
| **Leica** | `.rwl` `.dng` | Embedded JPEG / linear DNG reader / LibRaw | RWL is DNG-based and uses the DNG path. |
| **Hasselblad** | `.3fr` `.fff` | Embedded JPEG if present → LibRaw → WIC | |
| **Phase One / Leaf / Mamiya** | `.iiq` `.mos` `.mef` | Embedded JPEG if present → LibRaw → WIC | |
| **Epson** | `.erf` | Embedded JPEG → LibRaw → WIC | |
| **Minolta** | `.mrw` | LibRaw thumbnail → half-size sensor decode → WIC | |
| **Kodak** | `.dcr` `.kdc` | Embedded JPEG → LibRaw → WIC | |
| **DNG** (Adobe, Apple, phone makers, LUMEN RAW, …) | `.dng` | Embedded JPEG → 16-bit linear RGB DNG reader → LibRaw → WIC | ✅ Real iPhone DNG verified (4032 × 3024, Orientation 6). ✅ 16-bit linear DNG (LUMEN RAW export layout, incl. `ColorMatrix1` wide-gamut conversion) covered by unit tests. |

> Only Sony ARW (Alpha 7 V), Canon CR2 and DNG were verified against real camera files. The other brands use the same
> extension set as lumen-raw and rely on the generic TIFF-preview / LibRaw paths; if a specific model misbehaves,
> please open an issue with the camera model, file extension and what you see.

### Standard image formats

| Format | Extensions | Decoder | EXIF panel |
| --- | --- | --- | --- |
| JPEG | `.jpg` `.jpeg` `.jpe` `.jfif` | Windows WIC (original file) | ✅ |
| PNG | `.png` | Windows WIC | ✅ |
| TIFF (incl. 16-bit) | `.tif` `.tiff` | Windows WIC | ✅ |
| BMP | `.bmp` | Windows WIC | ✅ |
| GIF (first frame) | `.gif` | Windows WIC | ✅ |
| WebP | `.webp` | Windows WIC (WebP Image Extension on Windows 11) | ✅ |
| HEIC / HEIF | `.heic` `.heif` `.hif` | Bundled libheif (libde265) → Windows WIC | ✅ (verified with a real HEIC's EXIF) |
| AVIF | `.avif` | Bundled libheif + dav1d → Windows WIC | ✅ |

### Not supported

- **Sigma X3F**, **GoPro GPR**, **ARRI RAW** — the same three formats lumen-raw lists as unsupported.
- Animation in GIF/WebP/HEIC sequences: only the first frame is shown (still photos are the focus).
- Non-photo raster formats (SVG, PSD, …) stay with QuickLook's built-in Image Viewer.

### Comparison with lumen-raw

| Area | lumen-raw | This plugin |
| --- | --- | --- |
| RAW extension set | ARW SR2 SRF, CRW CR2 CR3, NEF NRW, RAF, RW2, ORF, PEF, SRW, RWL, 3FR FFF, IIQ MOS MEF, ERF MRW, DCR KDC, DNG | **Same set** (plus `.raw`), routed identically |
| Sony Alpha 7 V sizing / lossy Compressed RAW 2 | DefaultCropSize fix + embedded full-size JPEG fallback | Full-size `JpgFromRaw` embedded JPEG directly from the TIFF IFD chain (no LibRaw needed) |
| Nikon High Efficiency NEF | Embedded full-size JPEG | Embedded JPEG layer (first choice for all RAW) |
| 16-bit linear DNG (LUMEN exports) | `dng.py` (tifffile), linear → sRGB, ColorMatrix1 primaries | `LinearDngReader` (pure C#), same maths |
| Canon CR3 HDR-PQ HEVC previews | Decoded with FFmpeg (OpenCV) and PQ → SDR | Decoded with the bundled libde265 (worker threads) and the same PQ → SDR maths; no FFmpeg needed. Awaiting a real HDR-PQ CR3 sample for verification |
| Standard images | JPEG / PNG / TIFF | JPEG / PNG / TIFF / BMP / GIF / WebP / **HEIC / HEIF / AVIF** |
| Purpose | Full RAW editor | Quick Look preview + EXIF viewer (read-only, fast) |

## Languages and what QuickLook covers

### UI languages

| Software | UI languages |
| --- | --- |
| **QuickLook 4.6.0** (host) | 29 languages: العربية, Català, Deutsch, Ελληνικά, English, Español, Français, עברית, हिन्दी, Magyar, Indonesia, Italiano, 日本語, 한국어, मराठी, Norsk bokmål, Nederlands, Polski, Português (Brasil), Português (Portugal), Română, Русский, Slovenčina, Svenska, Türkçe, Українська, Tiếng Việt, 简体中文, 繁體中文 |
| **This plugin** (v1.2.13) | **English**, **简体中文 (Simplified Chinese)** and **繁體中文 (Traditional Chinese)** — chosen automatically from the Windows display language (`zh-CN` / `zh-SG` / `zh-Hans*` → 简体中文, `zh-TW` / `zh-HK` / `zh-MO` / `zh-Hant*` → 繁體中文, every other language → English). If the host thread reports a non-Chinese UI culture on a Chinese Windows, the plugin also checks `InstalledUICulture` and Win32 `GetUserDefaultUILanguage()`. This covers the viewer panel, chips, EXIF headings, enumerated EXIF values (exposure program, metering, flash, white balance…), preview-source labels and error messages. Documentation: [English](README.md) / [简体中文](README.zh-CN.md). |

More plugin UI languages are welcome — the strings are a small set of `Pick(zh, en)` pairs in `ExifReader.cs`, `PreviewPipeline.cs`, `PhotoPreviewPanel.cs` and the two decoders, so adding a language is a compact pull request.

### What QuickLook supports vs. what this plugin adds

| Area | QuickLook 4.6.0 built-in | This plugin |
| --- | --- | --- |
| Non-photo files | Text/code, Markdown, CSV, PDF, Office documents, archives, fonts, video & audio, email, certificates, PE/ELF, 60+ community plugins… | Not touched (left to QuickLook's own plugins) |
| Photo & RAW preview | Built-in Image Viewer (WIC / ImageMagick / Magick.NET — depends on its bundled LibRaw/exiv2), SVG, PSD, HDR, EXR, JPEG 2000, JXL, JXR, DICOM, APNG/animated GIF/WebP… | Takes over photo formats (priority 20 > ImageViewer 0): JPEG, PNG, TIFF, BMP, GIF, WebP, HEIC/HEIF, AVIF and camera RAW — with the embedded-camera-JPEG-first strategy and bundled libheif for HEIC/AVIF |
| EXIF data | No dedicated EXIF panel (only used for orientation/thumbnail) | Full EXIF panel: key chips, grouped sections, GPS, maker notes, all tags |
| New-camera RAW (Sony Alpha 7 V / ILCE-7M5) | Depends on the ImageViewer's bundled LibRaw version | Direct TIFF IFD `JpgFromRaw` extraction, 14-bit info, Sony RAW compression type, full-size preview for *Compressed RAW 2* |
| 16-bit linear RGB DNG | — | Built-in `LinearDngReader` (LUMEN RAW exports and similar, with `ColorMatrix1` conversion) |
| Languages | 29 UI languages | English + 简体中文 + 繁體中文 (follows the Windows display language) |

## Installation

1. Open [Releases](https://github.com/Chenghao999/quicklook-photo-exif-preview/releases) and download `QuickLook.Plugin.PhotoExifPreview-1.2.13.qlplugin`.
2. **Double-click** it (or select it in Explorer and press Space). QuickLook opens the plugin installer panel — click install.
3. Right-click the QuickLook tray icon → **Quit**, then start QuickLook again.
4. Select a photo in Explorer and press Space.

**Manual install**: extract `QuickLook.Plugin.PhotoExifPreview-1.2.13.zip` into

```
%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.PhotoExifPreview\
```

(for the portable edition: `UserData\QuickLook.Plugin\QuickLook.Plugin.PhotoExifPreview\` under the QuickLook program folder), then restart QuickLook.

**Uninstall**: delete the `QuickLook.Plugin.PhotoExifPreview` folder and restart QuickLook.

**Requirements**

- Windows 10 / 11 **x64** (Windows ARM64 works, but the x64 native libraries cannot load and the plugin falls back to embedded JPEG / WIC)
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.6.0 (built and tested against 4.6.0; earlier 4.x versions are untested)
- .NET Framework 4.6.2 or later (Windows 10/11 ship 4.8)
- Microsoft Visual C++ 2015–2022 x64 runtime is recommended (needed by the LibRaw / libheif native DLLs; the embedded-JPEG paths for Sony ARW, CR2, NEF, DNG and RAF do not need it)

## Usage

- Select a photo and press **Space**: photo on the left, EXIF panel on the right.
- Panel top: file name, format, size; parameter chips for Shutter / Aperture / ISO / Focal length / Exposure compensation; camera and lens.
- Grouped sections: **Shooting** (exposure program/mode, metering, flash, white balance, max aperture, brightness, contrast/saturation/sharpness…), **Gear** (body & lens serial numbers, lens specification…), **Image & file** (pixel dimensions, bit depth, RAW compression type, colour space, firmware, EXIF version), **Time** (with sub-seconds and UTC offset), **Location** (camera GPS), **Author & copyright**.
- **All EXIF tags (N)** at the bottom expands every directory and tag MetadataExtractor found (Sony maker notes, GPS, file metadata…).
- Press **`I`** (the preview window needs keyboard focus — click the photo or panel once) or click **Hide info** at the top right to collapse the panel.
- The badge in the bottom-left names the preview source, e.g. `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2 · 520 ms`.

## How it works

The RAW preview and metadata approach follows [hety0211/lumen-raw](https://github.com/hety0211/lumen-raw) (read-only reference — the project is **not forked** and no code was copied) and adapts it to QuickLook's .NET Framework 4.6.2 plugin environment:

- **QuickLook plugin model**: implements `QuickLook.Common.Plugin.IViewer` with `Priority = 20` (above the built-in ImageViewer at `0`, below PluginInstaller at `int.MaxValue`). `PluginManager` loads every `QuickLook.Plugin.*.dll` under `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\` recursively; a `.qlplugin` is a zip whose root contains `QuickLook.Plugin.Metadata.config` (`Namespace`, `Version`, `Description`). The UI is built entirely in C# (no XAML), so the net462 plugin cross-compiles on macOS/Linux with the .NET SDK.
- **Routing** (`PhotoFormats`): extension allow-list plus magic-number sniffing for files without an extension or with HEIF/AVIF/CR3/RAF/ORF/RW2/WebP containers.
- **Embedded JPEG extraction** (`EmbeddedPreviewExtractor`): walks the TIFF IFD chain (little/big endian, ORF/RW2 magic numbers), collects `JPEGInterchangeFormat/Length (0x0201/0x0202)` and JPEG-compressed strip entries `(0x0111/0x0117)`, reads the frame size from the JPEG SOF marker and keeps the largest candidate; RAF reads the offset/length at bytes 84/88. Where lumen-raw calls ExifTool when LibRaw cannot open a file (Sony *Compressed RAW 2* on the ILCE-7M5), this is a pure managed reader with no external dependency: extracting the Alpha 7 V preview takes about 4 ms.
- **16-bit linear DNG** (`LinearDngReader`): reads uncompressed 16-bit RGB/LinearRaw DNG strips (Predictor 1/2), applies ColorMatrix1 primaries conversion when present and the sRGB transfer curve via a 64K LUT, and downsamples to a 3840 px long edge for preview — mirroring lumen-raw's `dng.py` / `to_srgb_primaries`.
- **LibRaw** (`Sdcb.LibRaw` 0.21.1.7 + `Sdcb.LibRaw.runtime.win64`): native DLLs are preloaded from the plugin's `libraw\` folder (`libraw.dll`, renamed from `raw_r.dll` to match the P/Invoke name, plus `jpeg8.dll`, `lcms2.dll`, `zlib1.dll`); the plugin tries `ExportThumbnail` first and a half-size `DcrawProcess` decode second.
- **HEIF/AVIF** (`HeifDecoder`): ~10 libheif C API P/Invokes against `libheif\libheif.dll` (from `FileOnQ.Imaging.Heif` 1.0.1 native files, with `libde265.dll` for HEVC and `dav1d.dll` for AV1, about 2 MB total), falling back to WIC.
- **Canon CR3 HEVC** (`Cr3HevcPreview`): scans the first 4 MiB for a `PRVW` / `THMB` box carrying an `hvcC` payload, turns the `hvcC` parameter sets and `IMGD` picture NAL units into a NAL list, decodes with `libde265.dll` (already shipped; `de265_start_worker_threads` uses up to 4 workers, with a single-thread retry) and converts planar Y'CbCr directly to sRGB — BT.2020 PQ → SDR with the BT.2408 203-nit reference white and highlight roll-off, the same formulas as lumen-raw's `previews.py`.
- **Performance / multi-core**: HEVC worker threads (≤ 4); `LinearDngReader` splits output rows across cores with one FileStream per worker; WPF `BitmapImage` / `BitmapDecoder` / `TransformedBitmap` decoding runs in the plugin's background `Task` and the result is frozen before the UI thread assigns it; WIC originals larger than 3840 px on the long edge are decoded straight to 3840 px; `PreviewPipeline.Build` takes a `CancellationToken` that QuickLook's fast file switching uses to drop stale work.
- **EXIF** (`ExifReader`): MetadataExtractor 2.8.1 reads EXIF / GPS / Sony maker notes / HEIF metadata; common enumerations are localised to Chinese; Sony's `SonyRawFileType` (SubIFD tag `0x7000`) maps to `Sony Lossless Compressed RAW 2` etc.; bit depth comes from SubIFD `BitsPerSample`.
- **Size**: the package is about 3.8 MB (LibRaw + libheif native DLLs ~2 MB each side); Magick.NET (used by QuickLook's own ImageViewer, ~100 MB) is not needed.

## Project structure

```
quicklook-photo-exif-preview/
├── src/
│   ├── PhotoExifPreview.Core/              # cross-platform core (netstandard2.0 + net8.0)
│   │   ├── PhotoFormats.cs                 # extension / magic-number routing
│   │   ├── JpegProbe.cs                    # JPEG SOF size + APP1 orientation
│   │   ├── EmbeddedPreviewExtractor.cs     # TIFF IFD / RAF embedded JPEG extraction
│   │   ├── LinearDngReader.cs              # 16-bit linear RGB DNG reader (parallel row decode)
│   │   ├── Cr3HevcPreview.cs               # CR3 HEVC box parser + libde265 + PQ→SDR
│   │   ├── LibRawDecoder.cs                # Sdcb.LibRaw wrapper + native preloading
│   │   ├── HeifDecoder.cs                  # libheif P/Invoke
│   │   ├── ExifReader.cs / PhotoMetadata.cs
│   │   └── PreviewPipeline.cs              # layered preview decisions + orientation rules
│   ├── QuickLook.Plugin.PhotoExifPreview/  # net462 WPF plugin (no XAML)
│   │   ├── Plugin.cs                       # IViewer implementation
│   │   ├── PreviewSizing.cs                # window size from the photo aspect ratio
│   │   └── PhotoPreviewPanel.cs            # image area + EXIF panel
│   └── PhotoExifPreview.Cli/               # console verifier (photoexif)
├── tests/PhotoExifPreview.Tests/           # xUnit tests (92)
│   └── fixtures/                           # synthetic JPEGs (no personal data)
├── packaging/
│   ├── QuickLook.Plugin.Metadata.config    # .qlplugin metadata
│   └── pack.sh                             # builds and produces .qlplugin / .zip
├── .github/workflows/build.yml             # CI: tests + package
├── docs/
│   ├── SUPPORT.md / SUPPORT.zh-CN.md       # support matrix (EN / 中文)
│   ├── TESTING.md / TESTING.zh-CN.md       # testing plan (EN / 中文)
│   └── ROADMAP.md / ROADMAP.zh-CN.md       # next changes (EN / 中文)
├── README.zh-CN.md                         # Chinese translation
├── THIRD-PARTY-NOTICES.md
└── README.md
```

## Build and test from source

Only the .NET 8 SDK is required (macOS, Linux or Windows):

```bash
# 1. Unit tests (synthetic fixtures)
dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj

# 2. End-to-end smoke test with your own Sony ARW (the file is never committed)
PHOTOEXIF_TEST_ARW="/path/to/A7V06409.ARW" \
  dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj

# 3. Console verifier: prints EXIF, writes a preview image and report
dotnet run --project src/PhotoExifPreview.Cli -- /path/to/photo.ARW --out-dir out --all-tags
#    add --lang en for English report/EXIF labels

# 4. Package .qlplugin (output in artifacts/)
./packaging/pack.sh
```

On Windows you can point the CLI at the native folders from an extracted `.qlplugin` package to verify the LibRaw /
libheif paths: `PHOTOEXIF_LIBRAW_DIR=...\libraw`, `PHOTOEXIF_LIBHEIF_DIR=...\libheif`.

### Verification done locally (cross-built on macOS)

- `dotnet test`: **92 / 92 pass** (synthetic ARW/CR2/NEF/RAF TIFF structures, embedded JPEG extraction, EXIF parsing,
  orientation rules, 16-bit linear DNG decoding with strips / predictor / downscaling / ColorMatrix1 and parallel rows,
  CR3 HEVC box parsing, HEVC Y'CbCr → sRGB and PQ → SDR colour conversion (reference values from lumen-raw's maths),
  cancellation, libheif fallback).
- Real-sample CLI verification:
  - Sony Alpha 7 V `A7V06409.ARW` (41 MB, 14-bit, Sony Lossless Compressed RAW 2) → `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸`; EXIF `1/250 s · f/4 · ISO 100 · 200 mm · 0 EV · Sony ILCE-7M5 · FE 70-200mm F4 Macro G OSS II · 2026-11-29 16:48:57.865 (UTC+08:00)`;
  - Canon CR2 `IMG_0170.CR2` → `TIFF JPEG Strip · 5184 × 3456 · 全尺寸 · 应用方向 6`;
  - iPhone ProRAW DNG → `TIFF JPEG Strip · 4032 × 3024 · 全尺寸 · 应用方向 6`;
  - in-camera JPEG and a HEIC (EXIF read).
- **Not exercised on macOS**: the WPF interface and the Windows native paths (LibRaw / libheif), which need a Windows machine — see the checklist below.

## Windows verification checklist

1. Double-click `QuickLook.Plugin.PhotoExifPreview-1.2.13.qlplugin` → install in the QuickLook panel → quit and restart QuickLook.
2. Select an Alpha 7 V **ARW** and press Space:
   - upright, full 3:2 frame, no black borders or crop offset;
   - bottom-left badge: `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2`;
   - right panel shows the Shutter / Aperture / ISO / Focal / Exposure compensation chips, `Sony ILCE-7M5`, the lens and time; **All EXIF tags** expands the full list.
3. A portrait ARW (if the camera orientation sensor applies): upright, not rotated twice.
4. An ARW shot in lossy **Compressed RAW** (ARW 6.0): still shows the full-size embedded JPEG preview.
5. Press `I` / click the top-right button to toggle the panel; resize the window — the image keeps its aspect ratio.
6. Preview a JPEG / HEIC / PNG / TIFF: image and EXIF panel work; HEIC should decode through the bundled libheif even without Store extensions.
7. On problems, check `%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log` or send a screenshot of the on-screen message.

## Known limitations

- Native libraries (LibRaw / libheif / libde265) are **Windows x64** only; ARM64/x86 hosts fall back to embedded JPEG / WIC (LibRaw-only formats such as CR3 may not preview there).
- Canon CR3 HDR-PQ HEVC preview decoding is implemented (libde265 + PQ → SDR) but has only been exercised with synthetic bitstreams so far — verification with a real HDR-PQ CR3 sample (e.g. EOS R5 Mark II) is still pending.
- WebP relies on the Windows WIC codec (Windows 11 normally includes the WebP Image Extension).
- Animated GIF shows the first frame only.
- Preview decoding is capped at a 3840 px long edge for display (EXIF reading is unaffected; there is no export).
- UI languages: Simplified Chinese, Traditional Chinese and English (selected from the Windows display language; falls back to `InstalledUICulture` / `GetUserDefaultUILanguage()` when the host thread culture is not Chinese).
- Sigma X3F, GoPro GPR and ARRI RAW are not supported.

## Credits and license

- [lumen-raw](https://github.com/hety0211/lumen-raw) — reference for the layered RAW preview strategy, embedded-JPEG fallback, orientation combining rules and the linear DNG approach.
- [QL-Win/QuickLook](https://github.com/QL-Win/QuickLook) — host application and plugin interface.
- [LibRaw](https://www.libraw.org/) / [Sdcb.LibRaw](https://github.com/sdcb/Sdcb.LibRaw), [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet), [libheif](https://github.com/strukturag/libheif) / libde265 / dav1d.

This project's code is released under the [MIT License](LICENSE). Bundled third-party components are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
