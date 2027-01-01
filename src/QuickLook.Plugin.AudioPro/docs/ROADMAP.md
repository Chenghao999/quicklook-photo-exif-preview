# Roadmap · What to change next

**English** | [简体中文](ROADMAP.zh-CN.md)

## P0 — First beta (0.1.0-beta.1) — current

- [x] Project skeleton (`QuickLook.Plugin.AudioPro`), shared `MediaPreview.Core`, packaging (`pack.sh --plugin audio`)
- [x] Format whitelist covering the containers handled by other QuickLook media plugins
- [x] 29-language `Translations.config`, `UiTheme`, `PluginSettings`, English / Simplified Chinese README and docs
- [ ] Windows verification of the beta package (install, routing, theme, localisation)

## P1 — Playback and metadata panel

- Play audio files inside QuickLook with a compact transport (play / pause / seek / volume)
- Tags and technical data: title, artist, album, year, genre, track, duration, bitrate, sample rate, bit depth, channels
- Embedded cover art and lyrics
- Same interaction model as Photo Pro: toggleable info panel (`H`), settings stored through QuickLook's `SettingHelper`

## P2 — Depth and polish

- Waveform with playhead and vertical zoom
- Linear / log / mel spectrogram with frequency and time axes
- Multi-channel track display
- Tracker module order / pattern / row view

## Non-goals

- Network calls, telemetry or online lookups.
- Modifying the original audio file.
- Replacing QuickLook's own settings window.
