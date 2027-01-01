# Roadmap · What to change next

**English** | [简体中文](ROADMAP.zh-CN.md)

## P0 — First beta (0.1.0-beta.1) — current

- [x] Project skeleton (`QuickLook.Plugin.VideoPro`), shared `MediaPreview.Core`, packaging (`pack.sh --plugin video`)
- [x] Format routing covering the containers handled by QuickLook's built-in VideoViewer, VideoConMiniaturas, AlphaVideoViewer and SphereViewer; `.ts` / `.mts` checked for MPEG-TS sync bytes; `.lrv` stays with Photo Pro
- [x] 29-language `Translations.config`, `UiTheme` (dark / light), `PluginSettings`, English / Simplified Chinese README and docs (`SUPPORT`, `TESTING`, `ROADMAP`)
- [ ] Windows verification of the beta package (install, routing, theme, localisation)

## P1 — Playback and metadata panel (required capabilities)

### Playback

- [x] Play video inside QuickLook with the system / bundled decoders; graceful fallback when decoding fails
- [x] **Playback speed** (倍速播放): 0.5× – 4×, slow motion and fast-forward, reset to 1×
- [x] Play / pause, seek bar with picture-follows-seek preview, volume / mute
- [ ] Frame-step forward / backward and time display
- [x] Keyboard shortcuts consistent with Photo Pro (Space, arrow keys, `H` for the info panel)

### Metadata panel (shown by default)

- [x] **Panel visible by default** when a video opens; **`H` key or button hides / shows it**, and the state is remembered through QuickLook's `SettingHelper`; hidden panel can always be reopened
- [x] Format and container, video codec / profile / level, width × height, aspect ratio, frame rate (CFR / VFR), bitrate, duration, rotation, bit depth, chroma, colour space, HDR format (HDR10 / HLG / Dolby Vision), encoder tags
- [x] **Multiple audio tracks** (多音轨): list every audio track with codec, channels / layout, sample rate, bitrate and language; switch the active track
- [x] **Subtitles** (字幕): embedded subtitle tracks and **external subtitle files auto-loaded** from the same folder with the same base name (`.srt`, `.ass`, `.ssa`, `.vtt`, including language-suffixed names such as `movie.zh.srt`); **choose the subtitle track / language**, turn subtitles on or off, basic styling, text encoding detection (UTF-8 / UTF-16 / GBK / Big5 …)
- [x] **Histogram** of the current video frame (RGB + luminance / luminance only), drawn in the panel like Photo Pro, switchable colour mode
- [x] **Location**: GPS coordinates and offline reverse-geocoded place names (country / region / city / suburb), using the same GeoNames dataset as Photo Pro; English place names, Chinese in Chinese UI following Photo Pro's place-name rules
- [ ] Camera / phone model, creation time, timecode and other container tags

### Performance and multi-core scheduling

- [x] Keep decoding, metadata parsing, histogram computation and subtitle parsing off the UI thread
- [ ] Run independent work in parallel: frame histogram / thumbnail analysis, subtitle decode, neighbour prefetch
- [ ] Hardware-accelerated decoding where available; smooth 4K / 10-bit playback
- [ ] Result caching so reopening the same video is immediate

## P2 — Format depth and playback enhancements

- [ ] Transparent alpha videos (Alpha/RGB-split MP4 / MOV / M4V, Tencent VAP metadata)
- [ ] Hover thumbnails on the seek bar and picture-follows-seek (as in VideoConMiniaturas)
- [ ] HDR tone mapping, 8K and VFR files; AV1 / HEVC / VP9 refinement
- [ ] 360° spherical video (`.insv`, `.lrv`) moved from Photo Pro once playback lands
- [ ] Next / previous file navigation in the same folder (as in PlaylistNav)
- [ ] Subtitle vertical position / size / outline options

## P3 — Polish, localisation and consistency

- [ ] Native-speaker review of the 29-language `Translations.config`
- [ ] Windows test matrix on real hardware (see [TESTING.md](TESTING.md))
- [ ] Keep README / SUPPORT / TESTING / ROADMAP format and structure consistent with Photo Pro in English and Simplified Chinese

## Non-goals

- Network calls, telemetry, online subtitle download or online lookups.
- Modifying the original video file.
- Replacing QuickLook's own settings window.
