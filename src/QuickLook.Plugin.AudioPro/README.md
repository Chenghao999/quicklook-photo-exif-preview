# Audio Pro

**English** | [简体中文](README.zh-CN.md)

**Audio Pro** is the audio member of the QuickLook Pro plugin suite (Photo Pro · Video Pro · **Audio Pro**) for [QuickLook](https://github.com/QL-Win/QuickLook) on Windows.

> **Status: work in progress (skeleton).** The project, packaging and localisation are in place; audio playback, tags and the metadata panel are not implemented yet. Previewing a claimed format currently shows a placeholder panel. Do not install this package as a finished product.

## What it will do

- Play audio files inside QuickLook with a metadata panel beside or below the controls
- Tags and technical data: title, artist, album, year, genre, track, duration, bitrate, sample rate, bit depth, channels
- Embedded cover art, lyrics, waveform / spectrum views (planned)
- Same interaction model as Photo Pro: toggleable info panel (`H`), settings stored through QuickLook's `SettingHelper`

## Current skeleton

- Plugin priority **20** (above QuickLook's built-in `VideoViewer`, priority −3, which also plays audio files)
- Claims the audio extensions in `MediaPreview.Core/MediaFormats.cs` (MP3, FLAC, WAV, AAC, M4A, OGG, OPUS, WMA, AIFF, MIDI, …)
- Placeholder panel built in C# (no XAML, cross-compiles on macOS / Linux / Windows with the .NET 8 SDK)
- Localised UI with `Translations.config` covering all 29 QuickLook language blocks (English, 简体中文 and 繁體中文 maintained; other languages use English until translated)
- Version 0.1.0, package `QuickLook.Plugin.AudioPro-0.1.0.qlplugin`

## Build and package

```bash
dotnet build src/QuickLook.Plugin.AudioPro/QuickLook.Plugin.AudioPro.csproj -c Release
./packaging/pack.sh --plugin audio
# → artifacts/QuickLook.Plugin.AudioPro-<version>.qlplugin and .zip
```

Requires the .NET 8 SDK (`global.json`). The plugin targets .NET Framework 4.6.2 WPF and installs into QuickLook 4.6.0.

## Project structure

```
src/MediaPreview.Core/          shared with Video Pro: format detection, UI language helpers
src/QuickLook.Plugin.AudioPro/  this plugin (IViewer entry point, panel, Translations.config)
packaging/audiopro/             QuickLook plugin metadata (namespace, version, description)
tests/MediaPreview.Tests/       unit tests for the shared core
```

## Licence

GNU GPL v3.0 — see the repository [LICENSE](../../LICENSE). See also the [contributing guide](../../CONTRIBUTING.md).
