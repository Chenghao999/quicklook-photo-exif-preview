# Support Matrix · Video Pro

**English** | [简体中文](SUPPORT.zh-CN.md)

## 1. Scope

Video Pro is a QuickLook viewer plugin for video files on Windows and part of the QuickLook Pro suite (Photo Pro · Video Pro · Audio Pro).

## 2. Platform & host

| Item | Value |
| --- | --- |
| Host | QuickLook 4.6.0 on Windows 10 / 11 (x64, x86, ARM64) |
| Framework | .NET Framework 4.6.2 WPF, UI built in C# without XAML |
| Plugin priority | 20 (above QuickLook's built-in `VideoViewer` (priority −3)) |
| Network | None; the plugin is fully offline |
| Original files | Never modified |

## 3. Supported formats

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

## 4. Metadata panel content

- Format and container, video codec and profile, resolution, frame rate, bitrate, duration, rotation, HDR format
- Audio tracks: codec, channels, sample rate, language
- Subtitle tracks: embedded tracks and external subtitle files; track / language selection
- Timecode, creation time, camera / phone model
- Location: GPS coordinates and offline reverse-geocoded place names (country / region / city / suburb)
- Histogram of the current video frame (RGB + luminance or luminance only)
- Playback speed control, frame-step and seek preview
- Panel visible by default, toggled with `H`, state remembered through `SettingHelper`

## 5. QuickLook host features not covered

- QuickLook's own settings window; plugin preferences use `SettingHelper` under the `QuickLook.Plugin.VideoPro` domain.

## 6. Not supported (known limitations)

- GPS location tags are resolved offline to place names (country / region / city / suburb) with the same GeoNames dataset as Photo Pro; files without a location tag show —
- Files whose extension is outside the whitelist are not claimed (left to QuickLook)
- `.lrv` 360° proxy files stay with Photo Pro
- `.ts` / `.mts` files are only claimed when MPEG-TS sync bytes are found, so TypeScript sources are never hijacked
- No network access, no telemetry; the original video is never modified

## 7. Performance and multi-core scheduling

Playback runs in LibVLC (native threads, hardware acceleration where available); MediaInfo parsing runs off the UI thread; histogram snapshots are captured asynchronously.
