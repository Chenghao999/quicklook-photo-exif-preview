# Audio Pro

**English** | [简体中文](README.zh-CN.md)

**Audio Pro** is the audio member of the QuickLook Pro plugin suite for [QuickLook](https://github.com/QL-Win/QuickLook) on Windows: [Photo Pro](../../README.md) · [Video Pro](../QuickLook.Plugin.VideoPro/README.md) · **Audio Pro**.

[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](../../LICENSE)
[![Host](https://img.shields.io/badge/host-QuickLook%204.6.0-blue)](https://github.com/QL-Win/QuickLook)
[![Status](https://img.shields.io/badge/status-0.1.0--beta.1-orange)](https://github.com/Chenghao999/quicklook-photo-pro/releases)

> **Status: first beta (skeleton).** The project, packaging, localisation and format routing are in place; audio playback and the metadata panel are not implemented yet. Previewing a claimed format currently shows a placeholder panel. Install it to test routing, theming and localisation only.

## Documentation

- [Support matrix & capabilities](docs/SUPPORT.md) — formats, platform, limitations
- [Testing plan](docs/TESTING.md) — what is verified today and the Windows test checklist
- [Roadmap](docs/ROADMAP.md) — what to change next
- [Contributing guide](../../CONTRIBUTING.md) — how to report bugs and submit changes

## Supported formats (routing)

| Family | Extensions |
| --- | --- |
| Common music | `.mp3`, `.flac`, `.wav`, `.aac`, `.m4a`, `.m4b` |
| Vorbis / Opus | `.ogg`, `.oga`, `.opus`, `.spx` |
| Other lossless / lossy | `.wma`, `.ape`, `.alac`, `.wv`, `.mpc`, `.tta`, `.tak` |
| PCM / container audio | `.aif`, `.aiff`, `.aifc`, `.caf`, `.au`, `.snd`, `.voc` |
| Surround / cinema | `.ac3`, `.eac3`, `.dts`, `.mp2`, `.mka` |
| MIDI / tracker modules | `.mid`, `.midi`, `.mod`, `.s3m`, `.xm`, `.it`, `.669`, `.stm`, `.mtm` |
| DSD | `.dsf`, `.dff` |

- Priority **20**, above QuickLook's built-in `VideoViewer` (priority −3, which also plays audio files).
- MP3, FLAC, WAV, AAC, M4A, OGG, OPUS, WMA, AIFF, MIDI, tracker modules and the other audio formats in the table above.

## What it will do

- Play audio files inside QuickLook with a compact transport (play / pause / seek / volume / mute)
- **Multi-channel** output (多声道) using the system audio device, with downmix fallback
- **Metadata panel shown by default**, hidden / shown with `H` or a button and remembered through `SettingHelper` (same interaction as Photo Pro)
- Tags and technical data: title, artist, album, year, genre, track, duration, bitrate, sample rate, bit depth, channels / layout, codec
- **Cover art** (embedded and `cover.jpg` / `folder.jpg`) and **lyrics** (embedded and auto-loaded external `.lrc`, with language selection when several translations exist)
- **Multiple audio tracks in one file** (多音轨, e.g. `.mka`): list every track with language and switch the active track
- External `.lrc` / `.cue` / `.srt` text files auto-attached by base name, with text encoding detection

Later:

- Waveform with playhead and vertical zoom
- Linear / log / mel spectrogram with frequency and time axes
- Multi-channel track display
- Tracker module order / pattern / row view

## Current beta

- Placeholder panel built in C# (no XAML, cross-compiles on macOS / Linux / Windows with the .NET 8 SDK)
- Follows QuickLook's app theme (dark / light, same detection as Photo Pro)
- Localised UI with `Translations.config` covering all 29 QuickLook language blocks, with Simplified / Traditional Chinese and English maintained
- Settings stored per plugin domain through QuickLook's `SettingHelper`
- Package: `QuickLook.Plugin.AudioPro-0.1.0-beta.1.qlplugin` (install through QuickLook's plugin installer)

## Installation

1. Open [Releases](https://github.com/Chenghao999/quicklook-photo-pro/releases) and download `QuickLook.Plugin.AudioPro-0.1.0-beta.1.qlplugin`.
2. Install it through QuickLook's plugin installer, then quit and restart QuickLook.

**Manual install**: extract `QuickLook.Plugin.AudioPro-0.1.0-beta.1.zip` into QuickLook's plugin folder (`%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.AudioPro\`, portable: `UserData\QuickLook.Plugin\QuickLook.Plugin.AudioPro\`), then restart QuickLook.

## Build and package

```bash
dotnet build src/QuickLook.Plugin.AudioPro/QuickLook.Plugin.AudioPro.csproj -c Release
./packaging/pack.sh --plugin audio
# → artifacts/QuickLook.Plugin.AudioPro-0.1.0-beta.1.qlplugin and .zip
```

Requires the .NET 8 SDK (`global.json`). The plugin targets .NET Framework 4.6.2 WPF and installs into QuickLook 4.6.0.

## Project structure

```
src/MediaPreview.Core/          shared with Video Pro: format detection, UI language helpers
src/QuickLook.Plugin.AudioPro/  this plugin (IViewer entry point, panel, UiText, UiTheme, PluginSettings, Translations.config, docs/)
packaging/audiopro/             QuickLook plugin metadata (namespace, version, description)
tests/MediaPreview.Tests/       unit tests for the shared core
```

## About the author

I am a photography enthusiast. I built Photo Pro first for my own photo and RAW preview workflow, and while making it I found two more needs — video and audio — so Video Pro and Audio Pro were built as the other two members of the QuickLook Pro suite. They share the same foundations as Photo Pro, and I hope professional video and audio users can try these early versions and share feedback.

## Licence

GNU GPL v3.0 — see the repository [LICENSE](../../LICENSE). See also the [contributing guide](../../CONTRIBUTING.md).
