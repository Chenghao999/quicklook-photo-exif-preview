# Roadmap · What to change next

**English** | [简体中文](ROADMAP.zh-CN.md)

## P0 — First beta (0.1.0-beta.1) — current

- [x] Project skeleton (`QuickLook.Plugin.AudioPro`), shared `MediaPreview.Core`, packaging (`pack.sh --plugin audio`)
- [x] Format routing covering the formats handled by QuickLook's built-in VideoViewer, AudioViewer and TrackerPlayer
- [x] 29-language `Translations.config`, `UiTheme` (dark / light), `PluginSettings`, English / Simplified Chinese README and docs (`SUPPORT`, `TESTING`, `ROADMAP`)
- [ ] Windows verification of the beta package (install, routing, theme, localisation)

## P1 — Playback and metadata panel (required capabilities)

### Playback

- [x] Play audio inside QuickLook with a compact transport: play / pause, seek, volume / mute
- [x] Playback speed where useful and a keyboard-shortcut set consistent with Photo Pro
- [x] Multi-channel output (多声道) using the system's audio device; downmix fallback when a layout is unsupported
- [ ] Gapless / loop controls for repeated listening

### Metadata panel (shown by default)

- [x] **Panel visible by default** when an audio file opens; **`H` key or button hides / shows it**, and the state is remembered through QuickLook's `SettingHelper`; hidden panel can always be reopened
- [x] Basic tags: title, artist, album, album artist, year, genre, track / disc number, composer, comment
- [x] Technical data: container / codec, bitrate, sample rate, bit depth, channels / layout, duration, file size
- [x] **Cover art** embedded in the file and a separate `cover.jpg` / `folder.jpg` in the same folder
- [x] **Lyrics** embedded in tags and **external `.lrc` auto-loaded** from the same folder with the same base name; choose the lyrics language when several translations are present
- [x] **Multiple tracks in one file** (多音轨 containers such as `.mka`): list every audio track with codec, channels, sample rate and language; switch the active track
- [ ] **External subtitle / lyrics / cue files** auto-attached by base name (`.lrc`, `.cue`, `.srt`); text encoding detection (UTF-8 / UTF-16 / GBK / Big5 …)

### Performance and multi-core scheduling

- [ ] Keep decoding, tag parsing, waveform and spectrum computation off the UI thread
- [ ] Run independent work in parallel: tag reading, cover art decode, waveform / spectrum analysis, neighbour prefetch
- [ ] Result caching so reopening the same audio file is immediate

## P2 — Analysis views and format depth

- [ ] Waveform with playhead and vertical zoom
- [ ] Linear / log / mel spectrogram with frequency and time axes, colourbar and hover readout
- [ ] Tracker module order / pattern / row view (`mod`, `s3m`, `xm`, `it`, `669`, `stm`, `mtm`)
- [ ] Multi-channel track display for surround and cinema formats (AC3 / EAC3 / DTS / MKA)
- [ ] ReplayGain / integrated loudness display

## P3 — Polish, localisation and consistency

- [ ] Native-speaker review of the 29-language `Translations.config`
- [ ] Windows test matrix on real hardware (see [TESTING.md](TESTING.md))
- [ ] Keep README / SUPPORT / TESTING / ROADMAP format and structure consistent with Photo Pro in English and Simplified Chinese

## Non-goals

- Network calls, telemetry, online lyrics or cover-art lookups.
- Modifying the original audio file.
- Replacing QuickLook's own settings window.
