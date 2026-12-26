# Contributing · QuickLook Photo EXIF Preview

**English** | [简体中文](CONTRIBUTING.zh-CN.md)

Thanks for your interest in improving QuickLook Photo EXIF Preview! Bug reports, photo samples,
ideas, code, translations and documentation fixes are all welcome. This guide explains how to
contribute and the conditions a change needs to meet before it can be merged.

---

## Ways to contribute

| I want to… | Start here |
| --- | --- |
| Report a bug | [Bug report template](https://github.com/Chenghao999/quicklook-photo-exif-preview/issues/new?template=bug_report.yml) |
| Provide a photo / RAW sample | [Sample submission template](https://github.com/Chenghao999/quicklook-photo-exif-preview/issues/new?template=sample_submission.yml) |
| Suggest a feature or improvement | Check [docs/ROADMAP.md](docs/ROADMAP.md) and existing issues, then open a new issue |
| Submit code, translations or documentation | Read the [conditions for changes](#conditions-for-changes) below, then open a pull request |

### Reporting a bug

1. Check [docs/SUPPORT.md](docs/SUPPORT.md) first — it lists known limitations and the supported
   format matrix.
2. Use the bug report template and include:
   - plugin version, QuickLook version and Windows version (e.g. Windows 11 24H2 x64);
   - the photo format and how the file was produced (camera model, RAW compression mode, exporter);
   - what you expected and what actually happened, plus a screenshot if the panel looks wrong;
   - `%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log` if the preview failed.
3. Please open **one issue per problem** so each one can be tracked and verified separately.

### Sharing photo samples

Samples are the main way formats and camera-specific EXIF get verified (see the needed samples in
[docs/TESTING.md](docs/TESTING.md)).

- **Only share photos you own and are allowed to publish.** Use the sample submission template.
- Before uploading publicly, remove GPS location, camera owner name, serial numbers or faces — or
  share the file privately with the maintainer. A one-line description of where it was taken is enough.
- Prefer a download link or a GitHub attachment. **Never commit sample photos, RAW files or personal
  data to the repository**, and keep `docs/*.local.md` out of git (it is ignored).
- Samples are used only to build and test this plugin.

### Proposing a change

For anything larger than a small fix (a new format, a new dependency, a UI change, a behaviour
change), please open an issue first and wait for a maintainer's go-ahead. Check
[docs/ROADMAP.md](docs/ROADMAP.md) and closed issues for decisions that have already been made —
please do not reopen settled decisions without new evidence.

---

## Conditions for changes

Every pull request is expected to satisfy the following conditions.

### 1. Licence

- The project is released under **GNU GPL v3.0** ([LICENSE](LICENSE)). By submitting a contribution
  you agree that it is licensed under GPL-3.0.
- Only submit code and assets you wrote yourself, or that come from a source with a GPL-3.0-compatible
  licence. Do not copy code from incompatible projects.
- New third-party components or datasets must be compatible with GPL-3.0 and must be added to
  [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) with their licence and source.
- Do not remove or alter licence files, copyright notices or third-party notices.

### 2. Scope and design

- **One pull request = one topic.** Keep the diff focused; do not mix unrelated refactoring with
  features or fixes.
- **Offline only.** The plugin must never add network calls, telemetry or online lookups.
- **Non-destructive.** Preview the photo without changing it. Star ratings are written to an `.xmp`
  sidecar next to the photo; preview rotation, zoom and EXIF reading happen in memory. Never modify
  the original photo file.
- **Cross-platform build.** `PhotoExifPreview.Core` targets `netstandard2.0` and `net8.0`;
  `QuickLook.Plugin.PhotoExifPreview` targets `net462` WPF **without XAML** (UI is built in C# so it
  cross-compiles on macOS/Linux). Keep it building on macOS, Linux and Windows with the .NET 8 SDK.
- Do not bump the SDK version in `global.json` casually (it is pinned so Windows CI uses SDK 8 and
  does not split embedded resources into a separate assembly).
- Avoid new NuGet dependencies unless they were agreed in an issue first.
- Keep the UI thread free: decoding, EXIF parsing and geocoding stay off the UI thread where they
  already are, and long operations respect the existing cancellation and caching paths.
- **Releases are maintainer-only.** Do not change version numbers (`packaging/QuickLook.Plugin.Metadata.config`,
  `*.csproj`, README, `docs/*`), do not run `tools/release.py`, and do not commit `artifacts/`, `bin/`,
  `obj/` or `*.local.md`.

### 3. Tests

- Run `dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj` — all tests must pass.
- Logic changes need new or updated xUnit tests under `tests/PhotoExifPreview.Tests`. Use synthetic
  fixtures; never add real personal photos to the test suite.
- Format / decoding changes: document how you verified the change, for example with the CLI
  (`dotnet run --project src/PhotoExifPreview.Cli -- <file> --out-dir out --all-tags`).
- UI or Windows native-path changes should be tested on Windows; please say in the pull request what
  you verified and what still needs confirmation.
- CI (`.github/workflows/build.yml`, ubuntu + windows) must be green: unit tests pass and
  `./packaging/pack.sh` succeeds.

### 4. UI text and localisation

- Every user-facing string must work in **简体中文 (source), 繁體中文 and English** — add or update
  strings through the existing `UiText` / `Localized.Pick` pattern in all three places together.
- Traditional Chinese is derived from Simplified via the phrase table and character map in
  `ChineseTraditional.cs`. When you add characters or words that differ in Traditional Chinese, add
  them to the mapping and cover a representative string in the tests.
- The CLI (`--lang zh | zh-tw | en`) and automatic language detection
  (`UiLanguageDetector`, `CurrentUICulture` → `InstalledUICulture` → Win32) must keep working.

### 5. Place-name data and localisation policy

- Place-name data is generated **from original sources only** (GeoNames CC BY 4.0, Natural Earth
  public domain) by `tools/geonames/build_geo_data.py`. Do not copy third-party curated geodata.
- If you regenerate the dataset, commit all parts (`src/PhotoExifPreview.Core/Geo/geo-data.bin.gz.part*`),
  keep the loader's format version in sync, and update the attribution in
  [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) when sources change.
- In the Chinese UI, country and admin1 region names are Chinese for all countries. Mainland China,
  Hong Kong, Macao and Taiwan show Chinese place names using the mainland official naming:
  `台湾省` (Traditional `台灣省`), `香港特别行政区` (Traditional `香港特別行政區`),
  `澳门特别行政区` (Traditional `澳門特別行政區`), all with country `中国`. Other countries keep
  city / suburb names in English. Politically incorrect labels are not accepted.
- If a cache format or dataset format changes, bump the format version so stale caches are discarded.

### 6. Documentation

- Update **both English and Chinese** documents in the same pull request and keep them in sync:
  `README.md` / `README.zh-CN.md`, `docs/SUPPORT.md` / `docs/SUPPORT.zh-CN.md`,
  `docs/TESTING.md` / `docs/TESTING.zh-CN.md`, `docs/ROADMAP.md` / `docs/ROADMAP.zh-CN.md`.
- If you add or change tests, update the test counts in the README and testing docs.
- Format changes: update the support matrix in `docs/SUPPORT*.md` and the format matrix in
  `docs/TESTING*.md`; mark a row as verified only after it has really been confirmed on Windows.
- Wording conventions used throughout the project:
  - write the current camera as `Sony Alpha 7 V (ILCE-7M5)` (Chinese: `Sony Alpha 7 V（ILCE-7M5）`);
  - do not claim priority support such as “Alpha 7 V comes first” or “first-priority”;
  - the author section mentions only the camera the maintainer uses today, not older bodies;
  - Features stays short: a bold keyword plus one sentence, with details in `docs/SUPPORT`;
  - the contribution call-out stays its own paragraph;
  - release notes are written English first, then 简体中文 (maintainer only).

### 7. Commits and pull requests

- Commit subjects follow the existing Conventional Commit style: `feat:`, `fix:`, `docs:`, `chore:`,
  `ci:` and an optional scope, e.g. `feat(panel): …` — concise, imperative, one logical change per commit.
- Open the pull request against `main` and fill in the pull request template:
  - what changed and why, with a linked issue;
  - which commands you ran and their results (`dotnet test`, CLI verification, `./packaging/pack.sh`);
  - which Windows checks you did, if the change touches the UI or native libraries;
  - confirmation that English and Chinese docs are updated, with screenshots for visible UI changes.
- Keep pull requests free of binaries, build output, sample photos and personal data.
- By opening a pull request you confirm that the contribution meets the conditions above and is
  offered under GPL-3.0. No separate CLA is required.
- A maintainer reviews every pull request, CI must pass, and the maintainer may ask for changes or
  adjust/squash commits before merging.
- Please be respectful and discuss changes in good faith.

---

## What is not accepted

- Pull requests that change or remove the licence or third-party notices.
- Network calls, telemetry, analytics or online dependencies.
- Modifying original photo files (ratings go to the `.xmp` sidecar; preview operations stay in memory).
- Version bumps, release artifacts, generated build output or local notes committed to the repository.
- Personal photos, RAW samples or private metadata committed to git, or samples submitted without
  permission from the owner.
- New formats or camera support with no sample or no way to verify the change.
- Changes to the place-name localisation policy above (including politically incorrect labels).

---

## Build and test quick reference

Only the .NET 8 SDK is needed (macOS, Linux or Windows):

```bash
# Unit tests (synthetic fixtures)
dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj

# End-to-end smoke test with your own raw file (the file is never committed)
PHOTOEXIF_TEST_ARW="/path/to/your.ARW" \
  dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj

# Console verifier: prints EXIF, writes a preview image and report
dotnet run --project src/PhotoExifPreview.Cli -- /path/to/photo.ARW --out-dir out --all-tags
#    add --lang en or --lang zh-tw to change the report language

# Package .qlplugin (output in artifacts/)
./packaging/pack.sh
```

See [docs/TESTING.md](docs/TESTING.md) for the full Windows test matrix and regression checklist, and
[README.md](README.md#build-and-test-from-source) for the project layout.
