# Video Pro

**English** | [简体中文](README.zh-CN.md)

**Video Pro** is the video member of the QuickLook Pro plugin suite (Photo Pro · **Video Pro** · Audio Pro) for [QuickLook](https://github.com/QL-Win/QuickLook) on Windows.

> **Status: work in progress (skeleton).** The project, packaging and localisation are in place; video playback and the metadata panel are not implemented yet. Previewing a claimed format currently shows a placeholder panel. Do not install this package as a finished product.

## What it will do

- Play video files inside QuickLook and show a metadata panel beside the picture
- Container / codec information, resolution, frame rate, bitrate, duration, rotation, HDR format
- Audio tracks, subtitle tracks, timecode, creation time, camera / phone model, GPS
- Same interaction model as Photo Pro: toggleable info panel (`H`), settings stored through QuickLook's `SettingHelper`

## Current skeleton

- Plugin priority **20** (above QuickLook's built-in `VideoViewer`, priority −3)
- Claims the video extensions in `MediaPreview.Core/MediaFormats.cs` (MP4, MOV, MKV, AVI, WebM, MTS, INSV, …); `.lrv` 360° proxies stay with Photo Pro
- Placeholder panel built in C# (no XAML, cross-compiles on macOS / Linux / Windows with the .NET 8 SDK)
- Localised UI with `Translations.config` covering all 29 QuickLook language blocks (English, 简体中文 and 繁體中文 maintained; other languages use English until translated)
- Version 0.1.0, package `QuickLook.Plugin.VideoPro-0.1.0.qlplugin`

## Build and package

```bash
dotnet build src/QuickLook.Plugin.VideoPro/QuickLook.Plugin.VideoPro.csproj -c Release
./packaging/pack.sh --plugin video
# → artifacts/QuickLook.Plugin.VideoPro-<version>.qlplugin and .zip
```

Requires the .NET 8 SDK (`global.json`). The plugin targets .NET Framework 4.6.2 WPF and installs into QuickLook 4.6.0.

## Project structure

```
src/MediaPreview.Core/          shared with Audio Pro: format detection, UI language helpers
src/QuickLook.Plugin.VideoPro/  this plugin (IViewer entry point, panel, Translations.config)
packaging/videopro/             QuickLook plugin metadata (namespace, version, description)
tests/MediaPreview.Tests/       unit tests for the shared core
```

## Licence

GNU GPL v3.0 — see the repository [LICENSE](../../LICENSE). See also the [contributing guide](../../CONTRIBUTING.md).
