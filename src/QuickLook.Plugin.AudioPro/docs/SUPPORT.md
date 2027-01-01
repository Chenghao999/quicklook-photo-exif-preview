# Support Matrix · Audio Pro

**English** | [简体中文](SUPPORT.zh-CN.md)

## 1. Scope

Audio Pro is a QuickLook viewer plugin for audio files on Windows and part of the QuickLook Pro suite (Photo Pro · Audio Pro · Video Pro).

## 2. Platform & host

| Item | Value |
| --- | --- |
| Host | QuickLook 4.6.0 on Windows 10 / 11 (x64, x86, ARM64) |
| Framework | .NET Framework 4.6.2 WPF, UI built in C# without XAML |
| Plugin priority | 20 (above QuickLook's built-in `VideoViewer` (priority −3, which also plays audio files)) |
| Network | None; the plugin is fully offline |
| Original files | Never modified |

## 3. Supported formats

| Family | Extensions |
| --- | --- |
| Common music | `.mp3`, `.flac`, `.wav`, `.aac`, `.m4a`, `.m4b` |
| Vorbis / Opus | `.ogg`, `.oga`, `.opus`, `.spx` |
| Other lossless / lossy | `.wma`, `.ape`, `.alac`, `.wv`, `.mpc`, `.tta`, `.tak` |
| PCM / container audio | `.aif`, `.aiff`, `.aifc`, `.caf`, `.au`, `.snd`, `.voc` |
| Surround / cinema | `.ac3`, `.eac3`, `.dts`, `.mp2`, `.mka` |
| MIDI / tracker modules | `.mid`, `.midi`, `.mod`, `.s3m`, `.xm`, `.it`, `.669`, `.stm`, `.mtm` |
| DSD | `.dsf`, `.dff` |

## 4. Metadata panel content (planned)

- Panel visible by default, toggled with `H`, state remembered through `SettingHelper`
- Basic tags: title, artist, album, album artist, year, genre, track / disc, composer, comment
- Technical data: container / codec, bitrate, sample rate, bit depth, channels / layout, duration, file size
- Cover art (embedded and `cover.jpg` / `folder.jpg`) and lyrics (embedded and external `.lrc`, language selection)
- Multiple audio tracks in one file (`.mka`): track list with language and switching
- External text files (`.lrc`, `.cue`, `.srt`) auto-attached by base name with encoding detection
- Multi-channel output with downmix fallback; waveform and spectrum views in later versions

## 5. QuickLook host features not covered

- QuickLook's own settings window; plugin preferences use `SettingHelper` under the `QuickLook.Plugin.AudioPro` domain.

## 6. Not supported (known limitations)

- Playback, tags and the metadata panel are not implemented in this beta — a placeholder panel is shown
- Files whose extension is outside the whitelist are not claimed (left to QuickLook)
- No content probing yet: a file is claimed by extension only
- No network access, no telemetry; the original audio file is never modified

## 7. Performance and multi-core scheduling

Parsing and decoding will run off the UI thread. The current beta shows the placeholder panel synchronously.
