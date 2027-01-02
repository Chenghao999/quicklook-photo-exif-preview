# Photo Pro

**English** | [简体中文](README.zh-CN.md)

A photo preview plugin for [QuickLook](https://github.com/QL-Win/QuickLook) on Windows: **press Space to preview a photo — including camera RAW files — and read its complete EXIF data in a side panel.**

[![Release](https://img.shields.io/github/v/release/Chenghao999/quicklook-photo-pro?label=release&color=blue)](https://github.com/Chenghao999/quicklook-photo-pro/releases)
[![Downloads](https://img.shields.io/github/downloads/Chenghao999/quicklook-photo-pro/total?label=downloads&color=brightgreen)](https://github.com/Chenghao999/quicklook-photo-pro/releases)
[![GitHub stars](https://img.shields.io/github/stars/Chenghao999/quicklook-photo-pro.svg)](https://github.com/Chenghao999/quicklook-photo-pro/stargazers)
[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](LICENSE)
[![Build](https://github.com/Chenghao999/quicklook-photo-pro/actions/workflows/build.yml/badge.svg)](https://github.com/Chenghao999/quicklook-photo-pro/actions/workflows/build.yml)

[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64%20%7C%20x86%20%7C%20ARM64-0078D6?logo=windows&logoColor=white)](https://learn.microsoft.com/windows/)
[![UI languages](https://img.shields.io/badge/UI%20languages-29-blue)](https://github.com/Chenghao999/quicklook-photo-pro#languages-and-what-quicklook-covers)
[![Formats](https://img.shields.io/badge/formats-RAW%20%2B%20JPEG%20%2F%20PNG%20%2F%20HEIC%20%2F%20AVIF-informational)](https://github.com/Chenghao999/quicklook-photo-pro#supported-formats)

## Documentation

- [Supported formats & capabilities](docs/SUPPORT.md) — full support matrix, RAW pipeline, EXIF fields, platform requirements, limitations
- [Testing plan](docs/TESTING.md) — what is verified today, the Windows test matrix, localisation checks and the release regression checklist
- [Roadmap](docs/ROADMAP.md) — what to change next, including aligning the plugin with QuickLook's own `Translations.config` localisation
- [Contributing guide](CONTRIBUTING.md) — how to report bugs, share photo samples and submit changes, and the conditions every change must meet

## Other QuickLook plugins

Looking for something else? Browse the community-maintained [QuickLook Available Plugins wiki](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins) — many other excellent plugins (Office documents, archives, CAD, code, subtitles and more) are listed there for you to choose from.

## QuickLook Pro suite

| Plugin | Status | What it does |
| --- | --- | --- |
| **Photo Pro** (this page) | v4.1.0-beta.3 | Photo & camera RAW preview with a complete EXIF panel; read-only preview of Photoshop, Illustrator, Lightroom, Krita and Sketch project files |
| [Video Pro](https://github.com/Chenghao999/quicklook-video-pro) | 0.1.0-beta.2 | Video playback (LibVLC), metadata panel, playback speed, frame histogram, SRT/ASS/SSA/VTT subtitles, multiple audio tracks, offline GPS place names |
| [Audio Pro](https://github.com/Chenghao999/quicklook-audio-pro) | 0.1.0-beta.2 | Audio playback (LibVLC), tags, cover art, LRC lyrics with highlight, multiple audio tracks, playback speed |

---

## About the author

I am a photography enthusiast, and my camera is the **Sony Alpha 7 V (ILCE-7M5)** — the body I shoot with every day. Because of that, the Alpha 7 V is the one camera model I can guarantee works 100%: every release is tested against real Alpha 7 V ARW files, and the full shooting workflow — preview, panel, rating, caching, flipping through a folder — is something I use myself.

My own need is simple: browse photos in Explorer, tap Space and look at them quickly. Windows and QuickLook do not natively support camera RAW preview, and checking a photo's shooting information one photo at a time is a chore — you either open an editing app or dig through the file properties in Explorer. QuickLook's built-in Image Viewer only draws the picture as well: shutter speed, aperture, ISO and lens are nowhere to be seen, and ARW files from new bodies like the Alpha 7 V are not handled well (small thumbnail, wrong picture size, or the file does not open at all). None of this fits the "press Space and take a quick look" habit.

So I built this plugin for that exact habit: **press Space to preview a photo or camera RAW file, with the key shooting parameters and the complete EXIF data in a panel on the right** — everything you need without leaving Explorer or opening an editor. Besides the image itself, the panel lets you check at a glance:

- **Key parameters**: 35 mm equivalent focal length + aperture, shutter speed + ISO (fixed 2 × 2 cards at the top);
- **Shooting**: exposure compensation, exposure program / mode, metering mode, flash, white balance, focal length, max aperture, contrast / saturation / sharpness, and more;
- **Gear**: camera, lens, lens specification, lens / body serial number;
- **Image & file**: dimensions, bit depth, RAW compression type, colour space and ICC profile, orientation, firmware, file format and size;
- **Time, location and credits**: date taken / digitized / modified and time zone; GPS latitude, longitude and altitude when present, plus **offline place names** (country / region / city / suburb or district) resolved from the coordinates — English by default; in Chinese UI **country and admin1 region are Chinese**, mainland China and Hong Kong / Macao / Taiwan show Chinese place names (mainland official naming), and other countries keep city / suburb in English (see [Place-name localisation scope and rationale](#place-name-localisation-scope-and-rationale)); author, copyright, description and user comment;
- **Star rating**: XMP `xmp:Rating` from a Lightroom-style `.xmp` sidecar or XMP embedded in the file — shown in the panel and the photo's corner, and editable with `Ctrl` + `0`–`5` or a click on a star; changes are saved to the `.xmp` sidecar;
- **More metadata**: numeric Sony Lens ID → lens name (used when `LensModel` is missing, also shown in Gear); **IPTC** section (Title, Headline, Caption, Keywords, By-line, By-line title, Credit, Source, Copyright notice, Date created, Country / Province / City); GPS image direction, destination latitude / longitude / bearing / distance, track and speed (labelled true/magnetic north and km/h / mph / kn);
- **All EXIF tags**: an expandable dump of every tag the file contains.

Sony ARW and RAW files from other brands all go through the same preview pipeline (see [Supported formats](#supported-formats)). I made this plugin for myself first, and I hope it helps everyone who shares the same need — quick, no-fuss photo preview and shooting-info checks right inside QuickLook.

**Contributions are very welcome!** If you share the same need, you can help by sharing photo samples (RAW / HEIC / JPEG from other cameras and brands), extending the plugin to more formats, suggesting ways to make it more useful, or joining in to improve it together — please read the [contributing guide](CONTRIBUTING.md) and open an issue or a pull request. More photography enthusiasts are always welcome!

> ⭐ **If this plugin is useful to you, please give the project a Star so more people who preview RAW in QuickLook can find it.** Test **samples** (RAW / HEIC / JPEG from other cameras and brands) and **feedback** (bugs, feature ideas, translation fixes, new camera support) are equally welcome — samples and feedback keep the support list accurate and help everyone.

## Features

- **One-key preview**: Press Space on a photo in Explorer to preview it instantly — JPEG, PNG, TIFF, BMP, GIF, WebP, HEIC/HEIF, AVIF, and camera RAW from Sony, Canon, Nikon, Fujifilm, Panasonic, Olympus/OM System, Pentax, Samsung, Leica, Hasselblad, Phase One/Leaf/Mamiya, Epson, Minolta, Kodak and DNG.
- **Design project files (read-only)**: preview Photoshop `.psd` / `.psb` / `.psdt` (decodes the flattened composite image and shows colour mode, bit depth, channels, layer count, resolution, ICC profile and XMP title / author / copyright), Illustrator `.ai` saved with PDF compatibility (XMP metadata plus the largest embedded JPEG image when present), Krita `.kra` and Sketch `.sketch` (embedded preview image), and Lightroom catalogs `.lrcat` (catalogue version and photo / folder / collection counts — no picture). Project files never show the rating row, histogram, shooting chips or "no EXIF" hints; the panel only lists document details.
- **Compact address line**: photos with GPS place names show a compact line directly above the camera / lens lines, e.g. `中国 河南省 洛阳市 洛龙区`.
- **Full EXIF panel**: A side panel shows the key parameters first (35 mm equivalent focal length, aperture, shutter speed, ISO), then grouped sections for shooting settings, gear, image & file, time, GPS location (coordinates, altitude and country / region / city / suburb, with Chinese names for China / Hong Kong / Macao / Taiwan in Chinese UI), author & copyright, and every EXIF tag.
- **Star rating — view and edit**: Shows the photo's XMP star rating (0–5) from a Lightroom-style `.xmp` sidecar or XMP embedded in the file in the panel and the photo's top-left corner; press `Ctrl` + `0`–`5` or click a star to set it and the rating is saved to the `.xmp` sidecar next to the photo (the photo itself is never modified).
- **Sony Alpha 7 V (ILCE-7M5) ARW**: Reads the camera's full-size embedded JPEG (7008 × 4672) directly from the ARW container, so 14-bit *Lossless Compressed RAW 2* and *Compressed RAW 2* files open instantly without waiting for sensor decoding or a LibRaw update.
- **Broad RAW support**: Other cameras go through the same layered pipeline — embedded JPEG first, then LibRaw (bundled LibRaw 0.21.1 and a **LibRaw 202611 snapshot**), then Windows WIC — including Canon CR3 JPEG/HEVC (HDR PQ) previews and 16-bit linear DNG exports.
- **LibRaw 202611 snapshot**: Supports **Sony Alpha 7 V compressed RAW 2 / HQ (ARW6)** and **Nikon High Efficiency / High Efficiency★ NEF**; tested models include **Nikon Z50 II, Z5 II and Z8**. When the 202611 snapshot cannot decode a file, the plugin still falls back to the camera's embedded JPEG and notes it in the panel.
- **Correct orientation and no extra codecs**: Applies full EXIF Orientation 1–8 (rotations and mirrors), and decodes HEIC/HEIF/AVIF with a bundled libheif, falling back to Windows codecs.
- **Colour management**: Reads the embedded ICC profile (Display P3 from iPhones, Adobe RGB from cameras) or the EXIF colour-space tag (Adobe RGB / Interoperability Index R03) and converts wide-gamut previews to sRGB before display; the panel shows the ICC profile and the source badge notes `Display P3 → sRGB` etc.
- **Fast flipping**: Recently viewed photos, decoded bitmaps and a disk cache are kept, and the two previous / two next photos in the folder are prefetched in the background, so arrow-key browsing feels instant.
- **Handy controls**: Press `I` to hide or show the panel, `H` to show / hide the histogram below the camera & lens lines in the panel (the header switches between `Color` RGB and `White` luminance-only), `R` / `Shift+R` to rotate the preview 90° clockwise / counter-clockwise (`Ctrl+R` resets; the file is never modified), `1` or Ctrl + mouse wheel to zoom, drag to pan when zoomed, and pin the window on top so it stays in front while you work.
- **Architecture**: matches the official QuickLook host targets — native libraries ship for **x64, x86 and ARM64** under `libraw23/{x64,x86,arm64}` and `libheif/{x64,x86,arm64}`; the loader picks the folder matching the running process.
- **360° panoramas**: built-in 360° photo/video viewer (adapted from QuickLook.Plugin.SphereViewer; WebView2 + Photo Sphere Viewer / three.js): JPG/JPEG with XMP `GPano:ProjectionType=equirectangular` opens as an interactive sphere; Insta360 `.insp` (dual-fisheye photo) and `.lrv` / `.insv` (spherical video, `.insv` uses its `.lrv` proxy next to it) are stitched on the fly, with camera IMU data keeping the horizon level; drag to look around, wheel to zoom, arrow keys rotate, Esc returns. Plugin priority raised to 30 — no separate SphereViewer plugin needed.
- **HDR HEIC**: supports HDR HEIC — PQ / HLG primary images are tone-mapped to SDR (BT.2408 203-nit reference white with highlight roll-off); iPhone Apple HDR gain map photos show their SDR base image (the correct SDR rendition) and report `HDR metadata` in the panel (e.g. `HDR gain map · 5.301× headroom`) and in the source badge.
- **Dark / light theme**: follows QuickLook's own theme (Auto / Light / Dark) or the Windows apps theme, switching the image area, EXIF panel, badges and histogram between the dark and light (white) palettes.
- **Localisation**: ships `Translations.config` with all 29 QuickLook language blocks, read via QuickLook.Common `TranslationHelper`; English, 简体中文 and 繁體中文 are translated, the other 26 languages are fully machine-translated (first pass; corrections welcome). Follows the Windows display language with the Chinese Windows fallback detector.

## Supported formats

Every photo is routed by extension to the right decoder; RAW files share one layered preview pipeline. The full per-format matrix (including every decoder detail) lives in [Supported formats & capabilities](docs/SUPPORT.md).

### Camera RAW

| Brand | Extensions |
| --- | --- |
| **Sony** | `.arw` `.sr2` `.srf` |
| **Canon** | `.cr2` `.cr3` `.crw` |
| **Nikon** | `.nef` `.nrw` |
| **Fujifilm** | `.raf` |
| **Panasonic** | `.rw2` `.raw` |
| **Olympus / OM System** | `.orf` |
| **Pentax · Samsung · Leica** | `.pef` · `.srw` · `.rwl` |
| **Hasselblad · Phase One / Leaf / Mamiya** | `.3fr` `.fff` · `.iiq` `.mos` `.mef` |
| **Epson · Minolta · Kodak** | `.erf` · `.mrw` · `.dcr` `.kdc` |
| **DNG** (Adobe, Apple, phone makers, LUMEN RAW, …) | `.dng` (including 16-bit linear RGB DNG) |

Verified on real files: **Sony Alpha 7 V (ILCE-7M5) ARW** (14-bit, *Lossless Compressed RAW 2* and *Compressed RAW 2*, full-size 7008 × 4672 embedded JPEG; sensor decoding of Compressed RAW 2 and HQ / ARW6 is provided by the LibRaw 202611 snapshot), **Canon CR2**, **iPhone ProRAW DNG**, and 16-bit linear DNG.

**Tested with the LibRaw 202611 snapshot**: High Efficiency / High Efficiency★ NEF from the Nikon **Z50 II, Z5 II and Z8**, and Sony Alpha 7 V compressed RAW 2 / HQ (ARW6). When it cannot decode, the embedded JPEG is still used with a note in the panel. The other brands use the same extension set and layered pipeline but have not been individually verified yet — if a specific model misbehaves, please open an issue with the camera model, extension and what you see.

### Standard images

- **JPEG** `.jpg` `.jpeg` `.jpe` `.jfif` · **PNG** `.png` · **TIFF** `.tif` `.tiff` · **BMP** `.bmp` · **GIF** `.gif` (first frame) · **WebP** `.webp` — decoded by Windows WIC, EXIF panel available.
- **HEIC / HEIF** `.heic` `.heif` `.hif` · **AVIF** `.avif` — decoded by the bundled libheif (self-built libheif 1.23.7 / libde265 1.1.3 / dav1d 1.6.0 from official source; fallback to Windows codecs), EXIF panel available.

### How RAW files are previewed

1. **Embedded camera JPEG** — the largest JPEG inside the container (TIFF IFD `JpgFromRaw` / `PreviewImage` / JPEG strips, Fujifilm RAF header, Canon CR3 `PRVW` box) is read directly and shown full-size, instantly.
2. **Specialised decoders** — 16-bit linear RGB DNG exports (e.g. LUMEN RAW) use a built-in reader; Canon CR3 HDR-PQ files decode their HEVC preview with the bundled libde265 and tonemap PQ → SDR.
3. **LibRaw 202611 snapshot** — Sony Alpha 7 V compressed RAW 2 / HQ (ARW6) and Nikon High Efficiency / High Efficiency★ NEF (tested: Z50 II, Z5 II, Z8): half-size sensor decode converted to sRGB with the camera colour matrix; when it cannot decode, the embedded JPEG is still used with a note.
4. **LibRaw 0.21.1** — embedded thumbnail first, then a half-size sensor decode when no usable preview exists.
5. **Windows WIC** — last-resort fallback (e.g. with the Microsoft Raw Image Extension installed).

Orientation follows the embedded JPEG's own EXIF Orientation first, then the RAW's, using the same rules as lumen-raw.

### Design project files (read-only)

Project files are opened read-only and never modified. Each file type uses what it already stores inside:

| Format | Extensions | Preview |
| --- | --- | --- |
| **Photoshop** | `.psd` `.psb` `.psdt` | Flattened composite image decoded to RGB (raw / RLE / ZIP compression; RGB, Grayscale, CMYK, Indexed, Bitmap, Duotone and Lab modes; 8 / 16 / 32-bit). Multichannel documents fall back to the embedded JPEG thumbnail. Document panel: colour mode, bit depth, channels, layer count, resolution (DPI), ICC profile, XMP title / author / copyright / software / dates. |
| **Illustrator** | `.ai` (saved with PDF compatibility) | XMP metadata plus the largest embedded JPEG image when the file contains one. Vector artwork cannot be rendered here: vector-only files show the document details and a note. Legacy EPS-based `.ai` is not supported. |
| **Lightroom catalog** | `.lrcat` (SQLite) | Catalogue summary without a picture: catalogue version, photo count, folder count, collection count, file size. |
| **Krita** | `.kra` | Rendered `mergedimage.png` (or `preview.png`) plus dimensions, layer count and Krita version. |
| **Sketch** | `.sketch` | `previews/preview.png` plus dimensions and Sketch version. |

### Not supported

- **Sigma X3F**, **GoPro GPR**, **ARRI RAW**.
- Animated GIF / WebP / HEIC sequences: only the first frame is shown.
- SVG, GIMP `.xcf`, Affinity `.afphoto`, Adobe InDesign `.indd`, Clip Studio Paint `.clip`, Procreate and Lightroom preview caches (`.lrprev`) are not supported (some have dedicated QuickLook plugins); legacy EPS-based `.ai` is not supported and vector-only `.ai` shows metadata only.

The RAW extension set and pipeline are modelled after [lumen-raw](https://github.com/hety0211/lumen-raw); this plugin adds HEIC / HEIF / AVIF previews, a QuickLook-native EXIF panel, and caching / prefetching (see [docs/SUPPORT.md](docs/SUPPORT.md) for the full comparison).

## Languages and what QuickLook covers

### UI languages

| Software | UI languages |
| --- | --- |
| **QuickLook 4.6.0** (host) | 29 languages: العربية, Català, Deutsch, Ελληνικά, English, Español, Français, עברית, हिन्दी, Magyar, Indonesia, Italiano, 日本語, 한국어, मराठी, Norsk bokmål, Nederlands, Polski, Português (Brasil), Português (Portugal), Română, Русский, Slovenčina, Svenska, Türkçe, Українська, Tiếng Việt, 简体中文, 繁體中文 |
| **This plugin** (v4.1.0-beta.3) | **Ships its own `Translations.config` covering all 29 QuickLook language blocks**, read with QuickLook.Common's `TranslationHelper` using the plugin's own file path (same fallback order as QuickLook: exact locale → parent language → `en` → key). **English, 简体中文 and 繁體中文** are fully maintained; the other 26 languages have complete machine translations (first pass; native-speaker corrections welcome). Language detection still follows the Windows display language, with the `InstalledUICulture` / `GetUserDefaultUILanguage()` fallback for Chinese Windows. Core contains no UI text: string keys (`LocKeys`) plus an injected `UiLanguage.Get(key)` localizer. Documentation: [English](README.md) / [简体中文](README.zh-CN.md). |

Translations are welcome — every UI string lives in the matching language block of `src/QuickLook.Plugin.PhotoPro/Translations.config` (keys are listed in `src/PhotoPro.Core/LocKeys.cs`); machine or human translations are equally welcome, and `TranslationsConfigTests` checks that all keys exist in all 29 language blocks.

### Place-name localisation scope and rationale

In Chinese UI the plugin localises only **country** and **admin1 (state / province / region)** names; mainland China and Hong Kong / Macao / Taiwan show Chinese place names (with the mainland official naming), while **city and suburb names in other countries stay in their original English form**.

Literal translations of place names often differ from what people actually call them. For example, in New Zealand **Auckland City** is called "City" by everyone, not the literal "奥克兰大都会"; **Mission Bay** is called Mission Bay by locals, tourists and the Chinese-language internet — nobody says "教会湾". Those translations may be literal, but they are not the names people actually use, so they would only confuse users. The plugin therefore does not translate such names: country and admin1 region get Chinese names (e.g. `新西兰 / 奥克兰大区`), while city and suburb keep their original English names (`Auckland`, `Mission Bay`).


### What QuickLook supports vs. what this plugin adds

| Area | QuickLook 4.6.0 built-in | This plugin |
| --- | --- | --- |
| Non-photo files | Text/code, Markdown, CSV, PDF, Office documents, archives, fonts, video & audio, email, certificates, PE/ELF, 60+ community plugins… | Not touched (left to QuickLook's own plugins) |
| Photo & RAW preview | Built-in Image Viewer (WIC / ImageMagick / Magick.NET — depends on its bundled LibRaw/exiv2), SVG, PSD, HDR, EXR, JPEG 2000, JXL, JXR, DICOM, APNG/animated GIF/WebP… | Takes over photo formats (priority 31 > ImageViewer 0): JPEG, PNG, TIFF, BMP, GIF, WebP, HEIC/HEIF, AVIF and camera RAW — with the embedded-camera-JPEG-first strategy and bundled libheif for HEIC/AVIF |
| EXIF data | No dedicated EXIF panel (only used for orientation/thumbnail) | Full EXIF panel: key chips, grouped sections, GPS, maker notes, all tags |
| New-camera RAW (Sony Alpha 7 V / ILCE-7M5) | Depends on the ImageViewer's bundled LibRaw version | Direct TIFF IFD `JpgFromRaw` extraction, 14-bit info, Sony RAW compression type, full-size preview for *Compressed RAW 2* |
| 16-bit linear RGB DNG | — | Built-in `LinearDngReader` (LUMEN RAW exports and similar, with `ColorMatrix1` conversion) |
| Languages | 29 UI languages | English + 简体中文 + 繁體中文 (follows the Windows display language); see the place-name localisation scope above |

## Installation

1. Open [Releases](https://github.com/Chenghao999/quicklook-photo-pro/releases) and download `QuickLook.Plugin.PhotoPro-4.1.0-beta.3.qlplugin`.
2. **Double-click** it (or select it in Explorer and press Space). QuickLook opens the plugin installer panel — click install.
3. Right-click the QuickLook tray icon → **Quit**, then start QuickLook again.
4. Select a photo in Explorer and press Space.

**Manual install**: extract `QuickLook.Plugin.PhotoPro-4.1.0-beta.3.zip` into

```
%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.PhotoPro\
```

(for the portable edition: `UserData\QuickLook.Plugin\QuickLook.Plugin.PhotoPro\` under the QuickLook program folder), then restart QuickLook.

**Uninstall**: delete the `QuickLook.Plugin.PhotoPro` folder and restart QuickLook.

**Upgrading from 3.x (`QuickLook.Plugin.PhotoExifPreview`)**: 4.0 renames the assembly and namespace to `QuickLook.Plugin.PhotoPro`. Existing panel / histogram settings are migrated automatically on first run, and the old `PHOTOEXIF_*` environment variables are still read as a fallback. After installing, delete the old `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.PhotoExifPreview\` folder (or `UserData\QuickLook.Plugin\...` for the portable edition) and restart QuickLook — the new plugin already has higher priority (31 > 30), so it takes over immediately, but removing the old folder avoids loading both.

**Requirements**

- Windows 10 / 11 **x64, x86 or ARM64** (native libraries for all three architectures are bundled; on ARM64 Windows the official x64 QuickLook still loads the x64 libraries through emulation, and a native ARM64 host picks `arm64/`)
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.6.0 (built and tested against 4.6.0; earlier 4.x versions are untested)
- .NET Framework 4.6.2 or later (Windows 10/11 ship 4.8)
- Microsoft Visual C++ 2015–2022 runtime matching the process architecture (x64 / x86 / ARM64) is recommended (needed by the LibRaw / libheif native DLLs; the embedded-JPEG paths for Sony ARW, CR2, NEF, DNG and RAF do not need it)

## Usage

- Select a photo and press **Space**: photo on the left, EXIF panel on the right.
- Panel top: file name, format, size; parameter chips for Shutter / Aperture / ISO / Focal length / Exposure compensation; camera and lens.
- Grouped sections: **Shooting** (exposure program/mode, metering, flash, white balance, max aperture, brightness, contrast/saturation/sharpness…), **Gear** (body & lens serial numbers, lens specification, Sony Lens ID mapping…), **Image & file** (pixel dimensions, bit depth, RAW compression type, colour space, ICC profile, firmware, EXIF version), **Time** (with sub-seconds and UTC offset), **Location** (camera GPS coordinates, altitude, image direction / destination latitude, longitude, bearing / track / speed, and offline country / region / city / suburb), **Author & copyright**, **IPTC** (Title, Caption, Keywords, By-line, Copyright…).
- **All EXIF tags (N)** at the bottom expands every directory and tag MetadataExtractor found (Sony maker notes, GPS, file metadata…).
- Press **`I`** (the preview window needs keyboard focus — click the photo or panel once) or click **Hide info** at the top right to collapse the panel.
- Press **`Ctrl` + `0`–`5`** or click a star in the panel to set the star rating (`0` clears); it is saved to the `.xmp` sidecar next to the photo and shown in the panel and the photo's top-left corner.
- The badge in the bottom-left names the preview source, e.g. `Camera embedded JPEG · JpgFromRaw · 7008 × 4672 · full size · 14-bit · Sony Lossless Compressed RAW 2 · 520 ms`.

## How it works

The RAW preview and metadata approach follows [hety0211/lumen-raw](https://github.com/hety0211/lumen-raw) (read-only reference — the project is **not forked** and no code was copied) and adapts it to QuickLook's .NET Framework 4.6.2 plugin environment:

- **QuickLook plugin model**: implements `QuickLook.Common.Plugin.IViewer` with `Priority = 20` (above the built-in ImageViewer at `0`, below PluginInstaller at `int.MaxValue`). `PluginManager` loads every `QuickLook.Plugin.*.dll` under `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\` recursively; a `.qlplugin` is a zip whose root contains `QuickLook.Plugin.Metadata.config` (`Namespace`, `Version`, `Description`). The UI is built entirely in C# (no XAML), so the net462 plugin cross-compiles on macOS/Linux with the .NET SDK.
- **Star rating** (`XmpRatingWriter`): writes `xmp:Rating` into an existing `.xmp` sidecar (other fields preserved) or creates `NAME.xmp`; the photo file itself is never modified, and the memory / disk preview caches are refreshed with the new value.
- **Routing** (`PhotoFormats`): extension allow-list plus magic-number sniffing for files without an extension or with HEIF/AVIF/CR3/RAF/ORF/RW2/WebP containers.
- **Embedded JPEG extraction** (`EmbeddedPreviewExtractor`): walks the TIFF IFD chain (little/big endian, ORF/RW2 magic numbers), collects `JPEGInterchangeFormat/Length (0x0201/0x0202)` and JPEG-compressed strip entries `(0x0111/0x0117)`, reads the frame size from the JPEG SOF marker and keeps the largest candidate; RAF reads the offset/length at bytes 84/88. Where lumen-raw calls ExifTool when LibRaw cannot open a file (Sony *Compressed RAW 2* on the ILCE-7M5), this is a pure managed reader with no external dependency: extracting the Alpha 7 V preview takes about 4 ms.
- **16-bit linear DNG** (`LinearDngReader`): reads uncompressed 16-bit RGB/LinearRaw DNG strips (Predictor 1/2), applies ColorMatrix1 primaries conversion when present and the sRGB transfer curve via a 64K LUT, and downsamples to a 3840 px long edge for preview — mirroring lumen-raw's `dng.py` / `to_srgb_primaries`.
- **LibRaw 202611 snapshot** (`Raw23Decoder`): ships the only LibRaw runtime `libraw23\raw23_bridge.dll` (replacing the third-party LibRaw 0.21 / Sdcb.LibRaw packages), built from the official LibRaw 202611 snapshot source (pinned commit `a9a14b1970d1`, version `0.23.0-Snapshot202611`) plus `tools/raw23/raw23_bridge.cpp` by GitHub Actions (`.github/workflows/raw23.yml`, Windows runner + MSVC x64/x86/ARM64; single-threaded, no JPEG/LCMS/zlib dependencies, no third-party prebuilt binary; see `tools/raw23/README.md`). A tiny C ABI (`raw23_open` / `raw23_pixels` / `raw23_close`) exposes the snapshot's sensor decode for Sony ARW6 (Alpha 7 V compressed RAW 2 / HQ) and Nikon High Efficiency / High Efficiency★ NEF (tested on the Z50 II, Z5 II and Z8). The snapshot returns linear, camera-white-balanced 16-bit camera RGB; the plugin applies the camera colour matrix (rows normalised so white stays white, like LibRaw `cam_xyz_coeff` / lumen-raw), converts to linear sRGB and encodes 8-bit sRGB. When decoding fails it falls back to the embedded JPEG / later LibRaw layers with a note.
- **LibRaw** (`Sdcb.LibRaw` 0.21.1.7 + `Sdcb.LibRaw.runtime.win64`): native DLLs are preloaded from the plugin's `libraw\` folder (`libraw.dll`, renamed from `raw_r.dll` to match the P/Invoke name, plus `jpeg8.dll`, `lcms2.dll`, `zlib1.dll`); the plugin tries `ExportThumbnail` first and a half-size `DcrawProcess` decode second.
- **HEIF/AVIF** (`HeifDecoder`): ~10 libheif C API P/Invokes against `libheif\libheif.dll` (from `FileOnQ.Imaging.Heif` 1.0.1 native files, with `libde265.dll` for HEVC and `dav1d.dll` for AV1, about 2 MB total), falling back to WIC.
- **Canon CR3 HEVC** (`Cr3HevcPreview`): scans the first 4 MiB for a `PRVW` / `THMB` box carrying an `hvcC` payload, turns the `hvcC` parameter sets and `IMGD` picture NAL units into a NAL list, decodes with `libde265.dll` (already shipped; `de265_start_worker_threads` uses up to 4 workers, with a single-thread retry) and converts planar Y'CbCr directly to sRGB — BT.2020 PQ → SDR with the BT.2408 203-nit reference white and highlight roll-off, the same formulas as lumen-raw's `previews.py`.
- **Performance / multi-core**: HEVC worker threads (≤ 4); `LinearDngReader` splits output rows across cores with one FileStream per worker; WPF `BitmapImage` / `BitmapDecoder` / `TransformedBitmap` decoding runs in the plugin's background `Task` and the result is frozen before the UI thread assigns it; WIC originals larger than 3840 px on the long edge are decoded straight to 3840 px; `PreviewPipeline.Build` takes a `CancellationToken` that QuickLook's fast file switching uses to drop stale work.
- **ICC colour management** (`IccProfile` / `IccExtractor`): Core parses ICC v2/v4 matrix/TRC RGB profiles (`curv` tables/power, `para` parametric types 0–4; sRGB-equivalent profiles are skipped) and extracts embedded profiles from JPEG APP2 `ICC_PROFILE` segments and HEIC/HEIF/AVIF `colr` boxes (`prof` / `rICC`); when there is no embedded ICC but EXIF ColorSpace = Adobe RGB or Interoperability Index = R03, a generated built-in Adobe RGB (1998) ICC v4 is used. UI-decoded previews (original files via WIC, RAW embedded JPEGs) hand the source ICC bytes to WPF `ColorConvertedBitmap` (falling back to the unconverted bitmap on failure); libheif pixel output is converted by Core with matrix + tone-curve lookups. Matches lumen-raw by converting to the display (sRGB) space.
- **Localisation** (`UiLanguage` / `TranslationLoader` / plugin `UiText` + `Translations.config`): Core embeds no UI text — every string is a `LocKeys` constant looked up through an injected `UiLanguage` context (`Get(key)`). The plugin ships `Translations.config` next to its DLL and reads it with `QuickLook.Common.Helpers.TranslationHelper.Get(id, file, locale, failsafe)`; the fallback order matches QuickLook (exact locale → parent language → `en` → key). The CLI and tests read the same XML through `TranslationLoader`.
- **EXIF** (`ExifReader`): MetadataExtractor 2.8.1 reads EXIF / GPS / Sony maker notes / HEIF metadata; common enumerations are localised to Chinese; Sony's `SonyRawFileType` (SubIFD tag `0x7000`) maps to `Sony Lossless Compressed RAW 2` etc.; bit depth comes from SubIFD `BitsPerSample`.
- **Offline reverse geocoding** (`GeoGeocoder`): a compact dataset shipped next to `PhotoPro.Core.dll` (`Geo/geo-data.bin.gz.part*`, 1 MB parts concatenated by the loader), built by `tools/geonames/build_geo_data.py` from GeoNames (cities500, admin1 and country names, alternateNamesV2, CN full dump, CC BY 4.0) and Natural Earth country boundaries (public domain). Within 25 km, the most populous populated place is the **city**, and the nearest local place in the same region is the **suburb / district** (e.g. Mishixiang for Hangzhou, Tribeca for New York, Eifuku for Tokyo). In remote areas with nothing within 25 km, the nearest populated place within **150 km** still supplies the region and an approximate city, plus the nearest local place in that region as the suburb (e.g. a photo in rural Yunnan → `Yunnan / Jianshui / Guishan`); beyond that a 0.25° country raster supplies the country alone. Place names are English in English UI; in Chinese UI, country and admin1 region names are Chinese for all countries (from GeoNames alternateNamesV2 / official province names, OpenCC Traditional conversion). China (mainland) and Hong Kong / Macao / Taiwan also localise city / suburb names (mainland China uses the official full names from the GeoNames CN dump ADM2/ADM3/ADM4 rows, e.g. `中国 / 浙江省 / 杭州市 / 米市巷街道`, `中国 / 河南省 / 洛阳市 / 洛龙区`, 瀍河回族区; Hong Kong / Macao / Taiwan use cities500 embedded Chinese aliases; Taiwan = 台湾省 / 台灣省, Hong Kong = 香港特别行政区 / 香港特別行政區, Macao = 澳门特别行政区 / 澳門特別行政區, all under 中国), while city and suburb names in other countries stay in their original English form on purpose (see Place-name localisation scope and rationale). No network access is used, and the dataset is only decompressed on the first GPS lookup. `tools/geonames/build_immich_geodata.py` can also produce a Chinese-localised Immich `/build/geodata` pack from the same sources: mainland China uses official full administrative names, Hong Kong / Macao / Taiwan are grouped under 中国 with mainland official naming, and all other countries localise only country + admin1 region names while city / suburb names stay English; it also writes an `i18n-iso-countries` compatibility pack for older Immich versions.
- **Size**: the package is about 8.8 MB (LibRaw 0.21 + libheif native DLLs ~2 MB each, the LibRaw 202611 snapshot bridge ~1.2 MB plus the ~4.7 MB reverse-geocoding dataset); Magick.NET (used by QuickLook's own ImageViewer, ~100 MB) is not needed.

## Project structure

```
quicklook-photo-pro/
├── src/
│   ├── PhotoPro.Core/              # cross-platform core (netstandard2.0 + net8.0)
│   │   ├── PhotoFormats.cs                 # extension / magic-number routing
│   │   ├── JpegProbe.cs                    # JPEG SOF size + APP1 orientation
│   │   ├── EmbeddedPreviewExtractor.cs     # TIFF IFD / RAF embedded JPEG extraction
│   │   ├── LinearDngReader.cs              # 16-bit linear RGB DNG reader (parallel row decode)
│   │   ├── Cr3HevcPreview.cs               # CR3 HEVC box parser + libde265 + PQ→SDR
│   │   ├── LibRawDecoder.cs                # Sdcb.LibRaw wrapper + native preloading
│   │   ├── HeifDecoder.cs                  # libheif P/Invoke
│   │   ├── ExifReader.cs / PhotoMetadata.cs
│   │   ├── GeoGeocoder.cs                  # offline reverse geocoding (embedded GeoNames dataset)
│   │   ├── Geo/geo-data.bin.gz.part00..04  # dataset parts built by tools/geonames/build_geo_data.py
│   │   └── PreviewPipeline.cs              # layered preview decisions + orientation rules
│   ├── QuickLook.Plugin.PhotoPro/  # net462 WPF plugin (no XAML)
│   │   ├── Plugin.cs                       # IViewer implementation
│   │   ├── PreviewSizing.cs                # window size from the photo aspect ratio
│   │   └── PhotoPreviewPanel.cs            # image area + EXIF panel
│   └── PhotoPro.Cli/               # console verifier (photopro)
├── tools/geonames/build_geo_data.py       # rebuilds the embedded reverse-geocoding dataset
├── tools/geonames/build_immich_geodata.py # builds a Chinese-localised Immich /build/geodata pack
├── tools/release.py                       # one-command release (bump, test, pack, CI, checksums, publish)
├── tests/PhotoPro.Tests/           # xUnit tests (311)
│   └── fixtures/                           # synthetic JPEGs (no personal data)
├── packaging/
│   ├── QuickLook.Plugin.Metadata.config    # .qlplugin metadata
│   └── pack.sh                             # builds and produces .qlplugin / .zip
├── .github/workflows/build.yml             # CI: tests + package
├── docs/
│   ├── SUPPORT.md / SUPPORT.zh-CN.md       # support matrix (English / Chinese)
│   ├── TESTING.md / TESTING.zh-CN.md       # testing plan (English / Chinese)
│   └── ROADMAP.md / ROADMAP.zh-CN.md       # next changes (English / Chinese)
├── CONTRIBUTING.md / CONTRIBUTING.zh-CN.md # contributing guide and conditions for changes (EN / Chinese)
├── README.zh-CN.md                         # Chinese translation
├── THIRD-PARTY-NOTICES.md
└── README.md
```

## Build and test from source

Only the .NET 8 SDK is required (macOS, Linux or Windows):

```bash
# 1. Unit tests (synthetic fixtures)
dotnet test tests/PhotoPro.Tests/PhotoPro.Tests.csproj

# 2. End-to-end smoke test with your own Sony ARW (the file is never committed)
PHOTOPRO_TEST_ARW="/path/to/A7V06409.ARW" \
  dotnet test tests/PhotoPro.Tests/PhotoPro.Tests.csproj

# 3. Console verifier: prints EXIF, writes a preview image and report
dotnet run --project src/PhotoPro.Cli -- /path/to/photo.ARW --out-dir out --all-tags
#    add --lang en for English report/EXIF labels

# 4. Package .qlplugin (output in artifacts/)
./packaging/pack.sh

# 5. One-command release (notes file must contain PENDING_SHA256)
python3 tools/release.py 1.15.0 --notes-file /tmp/release-v1.15.0-notes.md
```

On Windows you can point the CLI at the native folders from an extracted `.qlplugin` package to verify the LibRaw /
libheif paths: `PHOTOPRO_LIBRAW_DIR=...\libraw`, `PHOTOPRO_LIBHEIF_DIR=...\libheif`.

### Verification done locally (cross-built on macOS)

- `dotnet test`: **317 / 317 pass** (`Translations.config` 29 language blocks / every key non-empty and translated / fallback and injected localizer tests; IPTC / GPS direction & destination fields / Sony Lens ID table tests; HDR HEIC (gain map metadata / PQ·HLG → SDR) tests; LibRaw 202611 camera-matrix → sRGB conversion and candidate extension checks; ICC colour management: matrix/TRC parsing, Display P3 / Adobe RGB → sRGB conversion, JPEG APP2 split segments and HEIF colr extraction, EXIF Adobe RGB fallback and embedded ICC precedence; format routing & magic numbers, synthetic ARW/CR2/NEF/RAF TIFF and CRX structures,
  embedded JPEG extraction, EXIF parsing, orientation rules, 16-bit linear DNG decoding with strips / predictor /
  downscaling / ColorMatrix1 and parallel rows, CR3 HEVC box parsing, HEVC Y'CbCr → sRGB and PQ → SDR colour
  conversion, caching / prefetching, XMP rating reading and sidecar writing, offline reverse geocoding (synthetic and
  real GeoNames lookups, city / suburb selection, 150 km remote fallback, country fallback, Chinese localisation for China / Hong Kong / Macao / Taiwan, country / region-only localisation for other countries, GPS fixture through EXIF), cancellation, libheif fallback).
- Real-sample CLI verification:
  - Sony Alpha 7 V `A7V06409.ARW` (41 MB, 14-bit, Sony Lossless Compressed RAW 2) → `Camera embedded JPEG · JpgFromRaw · 7008 × 4672 · full size`; EXIF `1/250 s · f/4 · ISO 100 · 200 mm · 0 EV · Sony ILCE-7M5 · FE 70-200mm F4 Macro G OSS II · 2026-11-29 16:48:57.865 (UTC+08:00)`;
  - Canon CR2 `IMG_0170.CR2` → `TIFF JPEG Strip · 5184 × 3456 · full size · apply orientation 6`;
  - iPhone ProRAW DNG → `TIFF JPEG Strip · 4032 × 3024 · full size · apply orientation 6`;
  - in-camera JPEG and a HEIC (EXIF read).
- **Not exercised on macOS**: the WPF interface and the Windows native paths (LibRaw / libheif), which need a Windows machine — see the checklist below.

## Windows verification checklist

1. Double-click `QuickLook.Plugin.PhotoPro-4.1.0-beta.3.qlplugin` → install in the QuickLook panel → quit and restart QuickLook.
2. Select an Alpha 7 V **ARW** and press Space:
   - upright, full 3:2 frame, no black borders or crop offset;
   - bottom-left badge: `Camera embedded JPEG · JpgFromRaw · 7008 × 4672 · full size · 14-bit · Sony Lossless Compressed RAW 2`;
   - right panel shows the 2 × 2 chips (35mm equiv. / Aperture / Shutter / ISO), `Sony ILCE-7M5`, the lens and time; **All EXIF tags** expands the full list.
   - press `Ctrl` + `3` (or click the third star): the rating row and the top-left ★ badge update, and `A7V06409.xmp` appears next to the ARW.
3. A portrait ARW (if the camera orientation sensor applies): upright, not rotated twice.
4. An ARW shot in lossy **Compressed RAW** (ARW 6.0): still shows the full-size embedded JPEG preview.
5. Press `I` / click the top-right button to toggle the panel; press `H` / click `Histogram (H)` to show / hide the histogram below the camera & lens lines in the panel (hidden by default, state remembered; the button at its top-right switches between `RGB` and `White`); press `R` / `Shift+R` / click `Rotate (R)` to rotate the preview (rotation badge shown; `Ctrl+R` resets); resize the window — the image keeps its aspect ratio.
6. Preview a JPEG / HEIC / PNG / TIFF: image and EXIF panel work; HEIC should decode through the bundled libheif even without Store extensions.
7. On problems, check `%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log` or send a screenshot of the on-screen message.

## Known limitations

- Native libraries (LibRaw / libheif / libde265) ship for **Windows x64, x86 and ARM64**; an architecture without matching binaries falls back to embedded JPEG / WIC (LibRaw-only formats such as CR3 may not preview there).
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

This project's code is released under the [GNU General Public License v3.0 (GPL-3.0)](LICENSE). Bundled third-party components are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); place-name data is © GeoNames (CC BY 4.0) and Natural Earth (public domain).
