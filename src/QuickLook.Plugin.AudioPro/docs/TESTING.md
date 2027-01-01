# Testing Plan · Audio Pro

**English** | [简体中文](TESTING.zh-CN.md)

## 1. What has already been verified

- `tests/MediaPreview.Tests` (shared MediaPreview.Core): format classification, the `.ts` / `.mts` transport-stream guard, extension-set overlap, 29-language translation blocks and language detection — all passing on every CI run (Ubuntu and Windows).
- Both plugin projects build on .NET 8 SDK (net462 WPF, cross-compiled) and package into `.qlplugin` on Windows CI.

## 2. Test levels

| Level | Where | What |
| --- | --- | --- |
| T0 | CI (Ubuntu + Windows) | `dotnet test` for PhotoExifPreview.Tests and MediaPreview.Tests; `packaging/pack.sh --plugin video/audio` |
| T1 | Windows manual | Install the `.qlplugin`, preview a claimed file, confirm the placeholder panel and title |
| T2 | Windows manual | Format matrix: a sample of each container family opens the placeholder, non-claimed files are left to QuickLook |
| T3 | Windows manual | Localisation: Simplified / Traditional Chinese and English UI, other QuickLook languages fall back sensibly |
| T4 | Windows manual | Robustness: missing / renamed file, read-only location, TypeScript `.ts` file is not hijacked |

## 3. T1 — Windows smoke test

1. Install `QuickLook.Plugin.AudioPro-0.1.0-beta.1.qlplugin` in QuickLook's plugin panel and restart QuickLook.
2. Select a audio file in Explorer and press Space.
3. Expected: the Audio Pro title, localised tagline, file name and "Work in progress" text; no crash.
4. Press Esc and repeat for a non-claimed file (it should open with QuickLook's own viewer).

## 4. T2 — Format matrix

Check one sample for each family listed in [SUPPORT.md](SUPPORT.md). During the beta every claimed file shows the placeholder panel.

## 5. T3 — Localisation checks

- `Translations.config` contains 29 QuickLook language blocks; tests cover Simplified Chinese, Traditional Chinese, English and German.
- Windows display language selects the UI language; Chinese Windows with an English host thread still resolves to Chinese via `UiLanguageDetector`.

## 6. T4 — Robustness and regression

- `.ts` file containing TypeScript source must not be claimed.
- `.lrv` stays with Photo Pro.
- Uninstalling Photo Pro / Audio Pro does not affect the other plugins.

## 7. Defect report template

Include plugin version, QuickLook version, Windows version, file extension / container, what you expected, what happened, and a screenshot.

## 8. Release regression checklist

- [ ] `dotnet test tests/PhotoExifPreview.Tests` and `tests/MediaPreview.Tests` pass
- [ ] `./packaging/pack.sh --plugin photo|video|audio` produces packages
- [ ] Windows smoke test (T1) and localisation (T3) pass
- [ ] Release notes list checksums and upgrade notes

## 9. Sample collection plan (community)

Share only files you own and may publish; remove GPS / personal metadata. Never commit samples to the repository.
