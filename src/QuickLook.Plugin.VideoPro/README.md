# Video Pro

**English** | [简体中文](README.zh-CN.md)

**Video Pro** is the video member of the QuickLook Pro plugin suite for [QuickLook](https://github.com/QL-Win/QuickLook) on Windows: [Photo Pro](../../README.md) · **Video Pro** · [Audio Pro](../QuickLook.Plugin.AudioPro/README.md).

[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](../../LICENSE)
[![Host](https://img.shields.io/badge/host-QuickLook%204.6.0-blue)](https://github.com/QL-Win/QuickLook)
[![Status](https://img.shields.io/badge/status-0.1.0--beta.2-orange)](https://github.com/Chenghao999/quicklook-photo-pro/releases)

> **Status: first beta — basic playback.** Video Pro plays videos with LibVLC (the FFmpeg-grade engine family used by IINA/mpv-style players), shows a MediaInfo metadata panel by default, and includes playback speed, a frame histogram, GPS/location tags, audio-track selection and external subtitle loading (SRT / ASS / SSA / VTT). Advanced features are still on the [roadmap](docs/ROADMAP.md).

## Documentation

- [Support matrix & capabilities](docs/SUPPORT.md) — formats, platform, limitations
- [Testing plan](docs/TESTING.md) — what is verified today and the Windows test checklist
- [Roadmap](docs/ROADMAP.md) — what to change next
- [Contributing guide](../../CONTRIBUTING.md) — how to report bugs and submit changes
- [QuickLook Available Plugins wiki](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins) — other excellent QuickLook plugins from the community

## Supported formats (routing)

| Family | Extensions |
| --- | --- |
| MP4 / QuickTime | `.mp4`, `.m4v`, `.mov`, `.qt`, `.3gp`, `.3g2`, `.3gpp`, `.3gpp2` |
| Matroska / WebM | `.mkv`, `.webm`, `.ogv`, `.ogm` |
| AVI / Windows Media | `.avi`, `.wmv`, `.asf`, `.dvr-ms`, `.wtv`, `.divx`, `.xvid` |
| Flash | `.flv`, `.f4v` |
| MPEG program / transport streams | `.mpg`, `.mpeg`, `.mpe`, `.mpv`, `.m1v`, `.m2v`, `.vob`, `.evo`, `.ts`, `.mts`, `.m2ts`, `.m2t`, `.tp`, `.trp` |
| Broadcast / editing | `.mxf`, `.dv`, `.amv`, `.mtv`, `.gxf` |
| RealMedia | `.rm`, `.rmvb` |
| Insta360 spherical video | `.insv` |

- Priority **20**, above QuickLook's built-in `VideoViewer` (priority −3).
- MP4, MOV, MKV, AVI, WebM, MTS, INSV and the other containers in the table above.
- `.lrv` 360° proxies stay with Photo Pro (priority 30).

## What it will do

- Play video files inside QuickLook with the system / bundled decoders, with a graceful fallback when decoding fails
- **Playback speed** control (倍速播放), from slow motion to fast-forward
- **Metadata panel shown by default** beside the picture: format and container, video codec and profile, resolution, frame rate, bitrate, duration, rotation, HDR format, audio tracks (codec, channels, sample rate, language)
- **Show / hide the info panel** (`H` key or a button, same interaction as Photo Pro); the choice is remembered through `SettingHelper`
- **Histogram** of the current video frame (RGB + luminance / luminance only), drawn in the panel like Photo Pro
- **Location**: GPS coordinates plus offline reverse-geocoded place names (country / region / city / suburb), same dataset as Photo Pro
- **External subtitles**: automatically load a subtitle file next to the video with the same base name (`.srt`, `.ass`, `.ssa`, `.vtt`) plus embedded subtitle tracks, and let you **choose the subtitle track / language**
- Frame-step, timecode, creation time, camera / phone model

Later:

- Hardware-accelerated decoding where available; 4K / 10-bit / HDR playback
- Hover thumbnails and picture-follows-seek preview
- Transparent alpha videos (Alpha/RGB-split MP4 / MOV / M4V, Tencent VAP)
- 360° spherical video (`.insv`, `.lrv`) moved from Photo Pro once playback lands

## Current beta

- UI built in C# without XAML (cross-compiles on macOS / Linux / Windows with the .NET 8 SDK)
- LibVLCSharp + LibVLC native runtime for playback; QuickLook.MediaInfo + MediaInfoLib for metadata
- Follows QuickLook's app theme (dark / light, same detection as Photo Pro)
- Localised UI with `Translations.config` covering all 29 QuickLook language blocks, with Simplified / Traditional Chinese and English maintained
- Settings stored per plugin domain through QuickLook's `SettingHelper`
- Package: `QuickLook.Plugin.VideoPro-0.1.0-beta.2.qlplugin` (install through QuickLook's plugin installer)

## Installation

1. Open [Releases](https://github.com/Chenghao999/quicklook-photo-pro/releases) and download `QuickLook.Plugin.VideoPro-0.1.0-beta.2.qlplugin`.
2. Install it through QuickLook's plugin installer, then quit and restart QuickLook.

**Manual install**: extract `QuickLook.Plugin.VideoPro-0.1.0-beta.2.zip` into QuickLook's plugin folder (`%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.VideoPro\`, portable: `UserData\QuickLook.Plugin\QuickLook.Plugin.VideoPro\`), then restart QuickLook.

## Build and package

```bash
dotnet build src/QuickLook.Plugin.VideoPro/QuickLook.Plugin.VideoPro.csproj -c Release
./packaging/pack.sh --plugin video
# → artifacts/QuickLook.Plugin.VideoPro-0.1.0-beta.2.qlplugin and .zip
```

Requires the .NET 8 SDK (`global.json`). The plugin targets .NET Framework 4.6.2 WPF and installs into QuickLook 4.6.0.

## Project structure

```
src/MediaPreview.Core/          shared with Audio Pro: format detection, UI language helpers
src/QuickLook.Plugin.VideoPro/  this plugin (IViewer entry point, panel, UiText, UiTheme, PluginSettings, Translations.config, docs/)
packaging/videopro/             QuickLook plugin metadata (namespace, version, description)
tests/MediaPreview.Tests/       unit tests for the shared core
```

## About the author

I am a photography enthusiast. I built Photo Pro first for my own photo and RAW preview workflow, and while making it I found two more needs — video and audio — so Video Pro and Audio Pro were built as the other two members of the QuickLook Pro suite. They share the same foundations as Photo Pro, and I hope professional video and audio users can try these early versions and share feedback.

## Licence

GNU GPL v3.0 — see the repository [LICENSE](../../LICENSE). See also the [contributing guide](../../CONTRIBUTING.md).
