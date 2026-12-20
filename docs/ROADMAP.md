# Roadmap · What to change next

**English** | [简体中文](ROADMAP.zh-CN.md)

Status: v1.1.1 (2026-12-20). Companion to [Support matrix](SUPPORT.md) and [Testing plan](TESTING.md).
Priorities: **P0** = blocks a trustworthy release, **P1** = next feature release, **P2** = nice to have.
Items marked ⬜ are not started; ✅ done.

## P0 — Windows verification and fixes

- ⬜ Install the v1.1.1 `.qlplugin` on Windows 10/11 x64 with QuickLook 4.6.0 and run the full T1 checklist
  ([Testing plan §3](TESTING.md#3-t1--windows-smoke-test-must-pass-first-priority)).
- ⬜ Verify the WPF panel rendering (fonts, dark palette, scroll, toggle button, `I` shortcut) and fix anything that
  differs from the design — the UI has only been compile-checked on macOS so far.
- ⬜ Verify the native DLL paths on Windows: LibRaw thumbnail/half-size decode (CR3/ORF/RW2 samples) and libheif
  HEIC/AVIF decoding; confirm the VC++ 2015–2022 x64 runtime error message when it is missing.
- ⬜ Capture real Windows screenshots (Chinese + English UI, A7M5 ARW with EXIF panel) and add them to the READMEs.

## P1 — Align localisation with QuickLook's own localisation system

**Current state (v1.1.1):** the plugin detects the language from `CultureInfo.CurrentUICulture` and selects between
two hard-coded strings via `Localized.Pick(language, zh, en)`; only `简体中文` and `English` exist; labels and
enumerated EXIF values live in `ExifReader.cs`, `PreviewPipeline.cs`, `LibRawDecoder.cs`, `HeifDecoder.cs`,
`PhotoPreviewPanel.cs`, `UiText.cs`.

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

## P1 — Canon CR3 HDR-PQ HEVC previews (parity with lumen-raw)

lumen-raw decodes HEVC previews embedded in CR3 files shot with HDR PQ (e.g. EOS R5 Mark II) with FFmpeg and maps
BT.2020 PQ to SDR. Planned for this plugin: ⬜ parse CR3 `PRVW` / `THMB` boxes for the HEVC payload, ⬜ decode with the
already bundled `libde265.dll` (or Windows Media Foundation when the HEVC extension is present), ⬜ PQ → SDR tone
mapping following lumen-raw's `previews.py`, ⬜ sample-based test with an R5 Mark II HDR CR3 and a unit test for the
box parser.

## P1 / P2 — Format and metadata depth

- ⬜ Collect real samples for the unverified brands (Nikon NEF incl. High Efficiency, Fujifilm RAF, Olympus ORF,
  Panasonic RW2, Pentax PEF, Samsung SRW, Leica RWL, Hasselblad 3FR/FFF, Phase One IIQ, Leaf MOS, Mamiya MEF,
  Epson ERF, Minolta RW, Kodak DCR/KDC, Canon CR3) and fix whatever the raw files reveal; mark each row in
  [SUPPORT](SUPPORT.md) as verified.
- ⬜ Confirm Phase One / Leaf upright-preview handling against samples (lumen-raw 2.3.3 fixed this with the same
  `thumb_flip` logic already implemented here).
- ⬜ Embedded ICC profile colour management for standard images (Display P3, Adobe RGB) and camera JPEGs flagged as
  Adobe RGB in EXIF — lumen-raw converts these to the display space.
- ⬜ Additional metadata: numeric Sony `LensID` → lens-name table, XMP / IPTC, GPS destination/direction fields.
- ⬜ HEIC/AVIF: verify 10-bit and grid images with real phone samples; confirm irot/imir transforms with libheif.
- ⬜ GoPro GPR / Sigma X3F / ARRI RAW remain unsupported unless a reliable decoder path is found (same as lumen-raw).

## P2 — Engineering and community

- ⬜ Add a `SHA256SUMS.txt` asset (and checksums in release notes) to every release, like lumen-raw does.
- ⬜ Automate the release step (version bump in `QuickLook.Plugin.Metadata.config` + both `.csproj` files, README
  asset names, `pack.sh`, `gh release create`, asset upload).
- ⬜ Add a Windows job to CI (`windows-latest`: tests + `pack.sh` in PowerShell/bash) alongside ubuntu.
- ⬜ Add `.github/ISSUE_TEMPLATE` for bug reports and photo-sample contributions (fields from the testing-plan
  template).
- ⬜ Trim the package: review the ~80 `netstandard` facade DLLs copied into the package and keep only what
  .NET Framework 4.6.2 actually needs.
- ⬜ Performance: build the "All EXIF tags" rows lazily when the section is expanded (currently created up front),
  warm up the native loaders at first use only.
- ⬜ Upstream listing: PR [QL-Win/QuickLook#2122](https://github.com/QL-Win/QuickLook/pull/2122) (docs Plugin
  Gallery) and Issue [#2123](https://github.com/QL-Win/QuickLook/issues/2123) (wiki Available Plugins) — follow up
  with reviewers; the older README PR [#2120](https://github.com/QL-Win/QuickLook/pull/2120) is still open.
- ⬜ Add screenshots and a short demo GIF to the READMEs once Windows testing is done.

## Non-goals

- Editing, developing, exporting or batch conversion — this is a Quick Look preview + EXIF viewer only.
- Replacing QuickLook's built-in plugins for non-photo formats.
