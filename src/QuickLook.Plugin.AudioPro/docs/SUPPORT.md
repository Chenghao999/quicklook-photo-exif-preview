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

- Play audio files inside QuickLook with a compact transport (play / pause / seek / volume)
- Tags and technical data: title, artist, album, year, genre, track, duration, bitrate, sample rate, bit depth, channels
- Embedded cover art and lyrics
- Same interaction model as Photo Pro: toggleable info panel (`H`), settings stored through QuickLook's `SettingHelper`

## 5. QuickLook host features not covered

- QuickLook's own settings window; plugin preferences use `SettingHelper` under the `QuickLook.Plugin.AudioPro` domain.

## 6. Not supported (known limitations)

- Playback, tags and the metadata panel are not implemented in this beta — a placeholder panel is shown
- Files whose extension is outside the whitelist are not claimed (left to QuickLook)
- No content probing yet: a file is claimed by extension only
- No network access, no telemetry; the original audio file is never modified

## 7. Performance and multi-core scheduling

Parsing and decoding will run off the UI thread. The current beta shows the placeholder panel synchronously.
