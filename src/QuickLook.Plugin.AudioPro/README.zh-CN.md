# Audio Pro

[English](README.md) | **简体中文**

**Audio Pro** 是 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 插件系列中的音频插件：[Photo Pro](../../README.zh-CN.md) · [Video Pro](../QuickLook.Plugin.VideoPro/README.zh-CN.md) · **Audio Pro**。

[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](../../LICENSE)
[![Host](https://img.shields.io/badge/host-QuickLook%204.6.0-blue)](https://github.com/QL-Win/QuickLook)
[![Status](https://img.shields.io/badge/status-0.1.0--beta.2-orange)](https://github.com/Chenghao999/quicklook-photo-pro/releases)

> **状态：第二个测试版——基础播放可用。** Audio Pro 使用 LibVLC（与 IINA / mpv 同类的 FFmpeg 级媒体引擎）播放音频，默认显示标签、技术信息、封面与内嵌 / 外部 LRC 歌词的元数据面板，高亮当前歌词行，并支持在单文件多音轨之间切换。波形 / 频谱视图仍在[后续修改计划](docs/ROADMAP.zh-CN.md)中。

## 文档

- [支持说明](docs/SUPPORT.zh-CN.md) — 格式、平台与限制
- [测试计划](docs/TESTING.zh-CN.md) — 已验证内容与 Windows 测试清单
- [后续修改计划](docs/ROADMAP.zh-CN.md) — 接下来要改什么
- [参与贡献](../../CONTRIBUTING.zh-CN.md) — 如何反馈问题与提交修改
- [QuickLook Available Plugins Wiki](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins) — 社区维护的其他优秀 QuickLook 插件

## 支持的格式（路由）

| 类别 | 扩展名 |
| --- | --- |
| 常见音乐 | `.mp3`、`.flac`、`.wav`、`.aac`、`.m4a`、`.m4b` |
| Vorbis / Opus | `.ogg`、`.oga`、`.opus`、`.spx` |
| 其他无损 / 有损 | `.wma`、`.ape`、`.alac`、`.wv`、`.mpc`、`.tta`、`.tak` |
| PCM / 容器音频 | `.aif`、`.aiff`、`.aifc`、`.caf`、`.au`、`.snd`、`.voc` |
| 环绕声 / 影院 | `.ac3`、`.eac3`、`.dts`、`.mp2`、`.mka` |
| MIDI / Tracker 模块 | `.mid`、`.midi`、`.mod`、`.s3m`、`.xm`、`.it`、`.669`、`.stm`、`.mtm` |
| DSD | `.dsf`、`.dff` |

- 优先级 **20**，高于QuickLook 内置 `VideoViewer`（优先级 −3，它也负责音频播放）。
- MP3、FLAC、WAV、AAC、M4A、OGG、OPUS、WMA、AIFF、MIDI、Tracker 模块等上表列出的音频格式。

## 本测试版已实现

- **LibVLC 播放**：广泛格式覆盖（MP3、FLAC、WAV、AAC、M4A、OGG、OPUS、WMA、APE、ALAC、AIFF、AC3/DTS、MIDI、Tracker 模块、DSD 等），播放 / 暂停、拖动进度、音量 / 静音、通过系统音频设备实现**多声道**输出
- **倍速播放** 0.5× – 4×（工具栏与 `+` / `-` 键）
- **默认显示元数据面板**，`H` 键或 ℹ 按钮隐藏 / 显示，通过 `SettingHelper` 记住
- **标签**（TagLibSharp）：标题、艺术家、专辑、专辑艺术家、年份、流派、音轨号、碟号、作曲、备注
- **技术信息**（MediaInfo）：格式、编码、时长、码率、采样率、位深、声道 / 布局、文件大小
- **封面**：内嵌封面以大图显示在中央，并出现在面板中
- **歌词**：内嵌歌词 + **同目录同名或带语言后缀的 `.lrc` 自动挂载**（如 `song.zh.lrc`）；高亮当前歌词行并预览下一行；优先选择与界面语言匹配的歌词文件
- **单文件多音轨**（如 `.mka`）：列出全部音轨并可切换当前音轨
- **快捷键**：`H` 面板、空格 播放 / 暂停、← / → 快退 / 快进 5 秒、↑ / ↓ 音量、`+` / `-` 倍速
- 跟随 QuickLook 深 / 浅色主题、29 语言 `Translations.config`，可与 Photo Pro、Video Pro 共存

## 后续计划

- 带播放头与纵向缩放的波形图
- 线性 / 对数 / mel 频谱图（含频率、时间坐标）
- 环绕声格式的多声道音轨显示、Tracker 模块 pattern 视图、ReplayGain

## 当前测试版

- 界面用 C# 构建（无 XAML，可在 macOS / Linux / Windows 用 .NET 8 SDK 交叉编译）
- 播放使用 LibVLCSharp + LibVLC 原生运行时；标签 / 封面 / 歌词使用 TagLibSharp；技术信息使用 QuickLook.MediaInfo + MediaInfoLib
- 跟随 QuickLook 应用主题（深 / 浅色，与 Photo Pro 相同的检测方式）
- 多语言界面：`Translations.config` 覆盖 QuickLook 全部 29 种语言块，简体中文、繁體中文与 English 为维护语言
- 设置通过 QuickLook 的 `SettingHelper` 按插件域保存
- 安装包：`QuickLook.Plugin.AudioPro-0.1.0-beta.2.qlplugin`（通过 QuickLook 插件安装器安装）

## 安装

1. 打开 [Releases](https://github.com/Chenghao999/quicklook-photo-pro/releases)，下载 `QuickLook.Plugin.AudioPro-0.1.0-beta.2.qlplugin`。
2. 通过 QuickLook 插件安装器安装，然后退出并重启 QuickLook。

**手动安装**：把 `QuickLook.Plugin.AudioPro-0.1.0-beta.2.zip` 解压到 QuickLook 插件目录（`%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.AudioPro\`，便携版为 `UserData\QuickLook.Plugin\QuickLook.Plugin.AudioPro\`），然后重启 QuickLook。

## 构建与打包

```bash
dotnet build src/QuickLook.Plugin.AudioPro/QuickLook.Plugin.AudioPro.csproj -c Release
./packaging/pack.sh --plugin audio
# → artifacts/QuickLook.Plugin.AudioPro-0.1.0-beta.2.qlplugin 与 .zip
```

需要 .NET 8 SDK（见 `global.json`）。插件目标框架为 .NET Framework 4.6.2 WPF，面向 QuickLook 4.6.0。

## 项目结构

```
src/MediaPreview.Core/          与 Video Pro 共享：格式判断、界面语言辅助
src/QuickLook.Plugin.AudioPro/  本插件（IViewer 入口、面板、UiText、UiTheme、PluginSettings、Translations.config、docs/）
packaging/audiopro/             QuickLook 插件元数据（命名空间、版本、描述）
tests/MediaPreview.Tests/       共享核心的单元测试
```

## 作者的话

我是一名摄影爱好者。最初为了自己的照片与 RAW 预览工作流做了 Photo Pro；在做的过程中又发现了两个新的需求——视频和音频，于是把 Video Pro 和 Audio Pro 作为 QuickLook Pro 系列的另外两个成员一起做了出来。它们沿用与 Photo Pro 相同的基础，希望视频和音频方向的专业用户能试用这些早期版本并提出反馈。

## 许可证

GNU GPL v3.0，见仓库 [LICENSE](../../LICENSE)。参与贡献请阅读[贡献指南](../../CONTRIBUTING.zh-CN.md)。
