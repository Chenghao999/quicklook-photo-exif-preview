# Video Pro

[English](README.md) | **简体中文**

**Video Pro** 是 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 插件系列中的视频插件：[Photo Pro](../../README.zh-CN.md) · **Video Pro** · [Audio Pro](../QuickLook.Plugin.AudioPro/README.zh-CN.md)。

[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](../../LICENSE)
[![Host](https://img.shields.io/badge/host-QuickLook%204.6.0-blue)](https://github.com/QL-Win/QuickLook)
[![Status](https://img.shields.io/badge/status-0.1.0--beta.2-orange)](https://github.com/Chenghao999/quicklook-photo-pro/releases)

> **状态：首个测试版——基础播放可用。** Video Pro 使用 LibVLC（与 IINA / mpv 同类的 FFmpeg 级媒体引擎）播放视频，默认显示 MediaInfo 元数据面板，并支持倍速播放、视频帧直方图、GPS / 地理位置标签、音轨选择与外部字幕（SRT / ASS / SSA / VTT）。高级功能见[后续修改计划](docs/ROADMAP.zh-CN.md)。

## 文档

- [支持说明](docs/SUPPORT.zh-CN.md) — 格式、平台与限制
- [测试计划](docs/TESTING.zh-CN.md) — 已验证内容与 Windows 测试清单
- [后续修改计划](docs/ROADMAP.zh-CN.md) — 接下来要改什么
- [参与贡献](../../CONTRIBUTING.zh-CN.md) — 如何反馈问题与提交修改
- [QuickLook Available Plugins Wiki](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins) — 社区维护的其他优秀 QuickLook 插件

## 支持的格式（路由）

| 类别 | 扩展名 |
| --- | --- |
| MP4 / QuickTime | `.mp4`、`.m4v`、`.mov`、`.qt`、`.3gp`、`.3g2`、`.3gpp`、`.3gpp2` |
| Matroska / WebM | `.mkv`、`.webm`、`.ogv`、`.ogm` |
| AVI / Windows Media | `.avi`、`.wmv`、`.asf`、`.dvr-ms`、`.wtv`、`.divx`、`.xvid` |
| Flash | `.flv`、`.f4v` |
| MPEG 节目 / 传输流 | `.mpg`、`.mpeg`、`.mpe`、`.mpv`、`.m1v`、`.m2v`、`.vob`、`.evo`、`.ts`、`.mts`、`.m2ts`、`.m2t`、`.tp`、`.trp` |
| 广播 / 剪辑 | `.mxf`、`.dv`、`.amv`、`.mtv`、`.gxf` |
| RealMedia | `.rm`、`.rmvb` |
| Insta360 全景视频 | `.insv` |

- 优先级 **20**，高于QuickLook 内置 `VideoViewer`（优先级 −3）。
- MP4、MOV、MKV、AVI、WebM、MTS、INSV 等上表列出的容器。
- `.lrv` 360° 代理仍归 Photo Pro（优先级 30）。

## 本测试版已实现

- **播放**（LibVLC）：广泛的容器 / 编码覆盖（MP4 / MOV / MKV / AVI / WebM / TS / M2TS / FLV / WMV 等），播放 / 暂停、拖动进度、音量、静音
- **倍速播放**：0.5× – 4×（工具栏列表与 `+` / `-` 键）
- **默认显示元数据面板**：格式、时长、文件大小、码率、视频编码 / Profile、分辨率、帧率、视频码率、位深、色彩空间、HDR 格式、旋转、创建时间、**GPS / 地理位置标签**、音轨（编码、声道、采样率、码率、语言）与字幕轨
- **显示 / 隐藏面板**：`H` 键或 ℹ 按钮，选择通过 QuickLook 的 `SettingHelper` 记住
- **视频帧直方图**（RGB + 亮度），随当前画面刷新，与 Photo Pro 一致
- **外部字幕自动挂载**：同目录同名的 `.srt`、`.ass`、`.ssa`、`.vtt`（支持 `movie.zh.srt` 这类语言后缀）；在下拉框中**选择字幕轨 / 语言**（外部文件与内嵌字幕轨）
- **多音轨**：在多个音轨之间切换；音量 / 静音
- 快捷键：`H` 面板、空格 播放 / 暂停、←/→ 快退 / 快进 5 秒、↑/↓ 音量、`+`/`-` 倍速

## 后续计划

- 逐帧步进、进度条悬停缩略图、HDR 色调映射、4K / 8K 优化
- 透明通道视频与 360° 全景视频（从 Photo Pro 迁入）

后续：

- 可用时启用硬件加速解码；4K / 10-bit / HDR 播放
- 悬停缩略图与拖动进度条实时预览画面
- 透明通道视频（Alpha/RGB 拼接 MP4 / MOV / M4V、腾讯 VAP）
- 播放功能完成后从 Photo Pro 迁入 360° 全景视频（`.insv`、`.lrv`）

## 当前测试版

- 界面用 C# 构建（无 XAML，可在 macOS / Linux / Windows 用 .NET 8 SDK 交叉编译）
- 播放使用 LibVLCSharp + LibVLC 原生运行时；元数据使用 QuickLook.MediaInfo + MediaInfoLib
- 跟随 QuickLook 应用主题（深 / 浅色，与 Photo Pro 相同的检测方式）
- 多语言界面：`Translations.config` 覆盖 QuickLook 全部 29 种语言块，简体中文、繁體中文与 English 为维护语言
- 设置通过 QuickLook 的 `SettingHelper` 按插件域保存
- 安装包：`QuickLook.Plugin.VideoPro-0.1.0-beta.2.qlplugin`（通过 QuickLook 插件安装器安装）

## 安装

1. 打开 [Releases](https://github.com/Chenghao999/quicklook-photo-pro/releases)，下载 `QuickLook.Plugin.VideoPro-0.1.0-beta.2.qlplugin`。
2. 通过 QuickLook 插件安装器安装，然后退出并重启 QuickLook。

**手动安装**：把 `QuickLook.Plugin.VideoPro-0.1.0-beta.2.zip` 解压到 QuickLook 插件目录（`%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.VideoPro\`，便携版为 `UserData\QuickLook.Plugin\QuickLook.Plugin.VideoPro\`），然后重启 QuickLook。

## 构建与打包

```bash
dotnet build src/QuickLook.Plugin.VideoPro/QuickLook.Plugin.VideoPro.csproj -c Release
./packaging/pack.sh --plugin video
# → artifacts/QuickLook.Plugin.VideoPro-0.1.0-beta.2.qlplugin 与 .zip
```

需要 .NET 8 SDK（见 `global.json`）。插件目标框架为 .NET Framework 4.6.2 WPF，面向 QuickLook 4.6.0。

## 项目结构

```
src/MediaPreview.Core/          与 Audio Pro 共享：格式判断、界面语言辅助
src/QuickLook.Plugin.VideoPro/  本插件（IViewer 入口、面板、UiText、UiTheme、PluginSettings、Translations.config、docs/）
packaging/videopro/             QuickLook 插件元数据（命名空间、版本、描述）
tests/MediaPreview.Tests/       共享核心的单元测试
```

## 作者的话

我是一名摄影爱好者。最初为了自己的照片与 RAW 预览工作流做了 Photo Pro；在做的过程中又发现了两个新的需求——视频和音频，于是把 Video Pro 和 Audio Pro 作为 QuickLook Pro 系列的另外两个成员一起做了出来。它们沿用与 Photo Pro 相同的基础，希望视频和音频方向的专业用户能试用这些早期版本并提出反馈。

## 许可证

GNU GPL v3.0，见仓库 [LICENSE](../../LICENSE)。参与贡献请阅读[贡献指南](../../CONTRIBUTING.zh-CN.md)。
