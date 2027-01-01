# Audio Pro

**English** | [简体中文](README.zh-CN.md)

**Audio Pro** is the audio member of the QuickLook Pro plugin suite for [QuickLook](https://github.com/QL-Win/QuickLook) on Windows: [Photo Pro](../../README.md) · [Video Pro](../QuickLook.Plugin.VideoPro/README.md) · **Audio Pro**.

[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](../../LICENSE)
[![Host](https://img.shields.io/badge/host-QuickLook%204.6.0-blue)](https://github.com/QL-Win/QuickLook)
[![Status](https://img.shields.io/badge/status-0.1.0--beta.2-orange)](https://github.com/Chenghao999/quicklook-photo-pro/releases)

> **Status: second beta — basic playback.** Audio Pro plays audio with LibVLC (the FFmpeg-grade engine family used by IINA/mpv-style players), shows tags, technical data, cover art and embedded / external LRC lyrics in a metadata panel shown by default, highlights the active lyric line, and switches between multiple audio tracks. Waveform / spectrum views are still on the [roadmap](docs/ROADMAP.md).

## Documentation

- [Support matrix & capabilities](docs/SUPPORT.md) — formats, platform, limitations
- [Testing plan](docs/TESTING.md) — what is verified today and the Windows test checklist
- [Roadmap](docs/ROADMAP.md) — what to change next
- [Contributing guide](../../CONTRIBUTING.md) — how to report bugs and submit changes
- [QuickLook Available Plugins wiki](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins) — other excellent QuickLook plugins from the community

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

## Features in this beta

- **Playback with LibVLC:** broad format coverage (MP3, FLAC, WAV, AAC, M4A, OGG, OPUS, WMA, APE, ALAC, AIFF, AC3/DTS, MIDI, tracker modules, DSD, …), play / pause, seek bar, volume / mute, **multi-channel** output through the system audio device
- **Playback speed** 0.5× – 4× (toolbar and `+` / `-` keys)
- **Metadata panel shown by default**, hidden / shown with `H` or ℹ and remembered through `SettingHelper`
- **Tags** (TagLibSharp): title, artist, album, album artist, year, genre, track, disc, composer, comment
- **Technical data** (MediaInfo): format, codec, duration, bitrate, sample rate, bit depth, channels / layout, file size
- **Cover art** shown large in the centre and in the panel (embedded artwork)
- **Lyrics**: embedded lyrics and **external `.lrc` auto-loaded** from the same folder with the same base name or a language suffix (`song.zh.lrc`); the current line is highlighted and the next line previewed; the lyrics file matching the UI language is preferred
- **Multiple audio tracks in one file** (多音轨, e.g. `.mka`): list all tracks and switch the active one
- **Keyboard:** `H` panel, Space play / pause, ← / → seek 5 s, ↑ / ↓ volume, `+` / `-` speed
- Follows QuickLook's dark / light theme, 29-language `Translations.config`, installs alongside Photo Pro and Video Pro

## Still planned

- Waveform with playhead and vertical zoom
- Linear / log / mel spectrogram with frequency and time axes
- Multi-channel track display for surround formats, tracker module pattern view, ReplayGain

## Current beta

- UI built in C# without XAML (cross-compiles on macOS / Linux / Windows with the .NET 8 SDK)
- LibVLCSharp + LibVLC native runtime for playback; TagLibSharp for tags / cover / lyrics; QuickLook.MediaInfo + MediaInfoLib for technical data
- Follows QuickLook's app theme (dark / light, same detection as Photo Pro)
- Localised UI with `Translations.config` covering all 29 QuickLook language blocks, with Simplified / Traditional Chinese and English maintained
- Settings stored per plugin domain through QuickLook's `SettingHelper`
- Package: `QuickLook.Plugin.AudioPro-0.1.0-beta.2.qlplugin` (install through QuickLook's plugin installer)

## Installation

1. Open [Releases](https://github.com/Chenghao999/quicklook-photo-pro/releases) and download `QuickLook.Plugin.AudioPro-0.1.0-beta.2.qlplugin`.
2. Install it through QuickLook's plugin installer, then quit and restart QuickLook.

**Manual install**: extract `QuickLook.Plugin.AudioPro-0.1.0-beta.2.zip` into QuickLook's plugin folder (`%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.AudioPro\`, portable: `UserData\QuickLook.Plugin\QuickLook.Plugin.AudioPro\`), then restart QuickLook.

## Build and package

```bash
dotnet build src/QuickLook.Plugin.AudioPro/QuickLook.Plugin.AudioPro.csproj -c Release
./packaging/pack.sh --plugin audio
# → artifacts/QuickLook.Plugin.AudioPro-0.1.0-beta.2.qlplugin and .zip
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
