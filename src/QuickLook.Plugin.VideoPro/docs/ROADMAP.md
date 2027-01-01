# Roadmap · What to change next

**English** | [简体中文](ROADMAP.zh-CN.md)

## P0 — First beta (0.1.0-beta.1) — current

- [x] Project skeleton (`QuickLook.Plugin.VideoPro`), shared `MediaPreview.Core`, packaging (`pack.sh --plugin video`)
- [x] Format whitelist covering the containers handled by other QuickLook media plugins
- [x] 29-language `Translations.config`, `UiTheme`, `PluginSettings`, English / Simplified Chinese README and docs
- [ ] Windows verification of the beta package (install, routing, theme, localisation)

## P1 — Playback and metadata panel

- Play video files inside QuickLook with the system / bundled decoders, with a graceful fallback when decoding fails
- Metadata panel beside the picture: container, video codec and profile, resolution, frame rate, bitrate, duration, rotation, HDR format
- Audio tracks (codec, channels, sample rate, language), subtitle tracks, timecode, creation time, camera / phone model, GPS
- Frame-step, seek preview, and the same panel toggle (`H`) and `SettingHelper` persistence as Photo Pro

## P2 — Depth and polish

- Hardware-accelerated decoding where available; 4K / 10-bit / HDR playback
- Hover thumbnails and picture-follows-seek preview
- Transparent alpha videos (Alpha/RGB-split MP4 / MOV / M4V, Tencent VAP)
- 360° spherical video (`.insv`, `.lrv`) moved from Photo Pro once playback lands

## Non-goals

- Network calls, telemetry or online lookups.
- Modifying the original video file.
- Replacing QuickLook's own settings window.
