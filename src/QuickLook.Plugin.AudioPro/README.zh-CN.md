# Audio Pro

[English](README.md) | **简体中文**

**Audio Pro** 是 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 插件系列中的音频插件：[Photo Pro](../../README.zh-CN.md) · [Video Pro](../QuickLook.Plugin.VideoPro/README.zh-CN.md) · **Audio Pro**。

[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](../../LICENSE)
[![Host](https://img.shields.io/badge/host-QuickLook%204.6.0-blue)](https://github.com/QL-Win/QuickLook)
[![Status](https://img.shields.io/badge/status-0.1.0--beta.1-orange)](https://github.com/Chenghao999/quicklook-photo-pro/releases)

> **状态：首个测试版（项目骨架）。** 工程、打包、多语言与格式路由已就绪；音频播放与元数据面板尚未实现，目前预览会显示占位页。此版本仅用于验证接管、主题与多语言。

## 文档

- [支持说明](docs/SUPPORT.zh-CN.md) — 格式、平台与限制
- [测试计划](docs/TESTING.zh-CN.md) — 已验证内容与 Windows 测试清单
- [后续修改计划](docs/ROADMAP.zh-CN.md) — 接下来要改什么
- [参与贡献](../../CONTRIBUTING.zh-CN.md) — 如何反馈问题与提交修改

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

## 计划功能

- 在 QuickLook 内播放音频，提供简洁的播放控件（播放 / 暂停 / 进度 / 音量 / 静音）
- **多声道**输出：通过系统音频设备播放，不支持时回退为混音
- **默认显示元数据面板**，`H` 键或按钮隐藏 / 显示，通过 `SettingHelper` 记住（与 Photo Pro 一致）
- 标签与技术信息：标题、艺术家、专辑、年份、流派、音轨号、时长、码率、采样率、位深、声道 / 布局、编码
- **封面**（内嵌与 `cover.jpg` / `folder.jpg`）与**歌词**（内嵌与自动挂载外部 `.lrc`，多语言译本时可选语言）
- **单文件多音轨**（如 `.mka`）：列出每条音轨及语言，可切换当前音轨
- 按同名自动关联外部 `.lrc` / `.cue` / `.srt` 文本文件，并识别文本编码

后续：

- 带播放头与纵向缩放的波形图
- 线性 / 对数 / mel 频谱图（含频率、时间坐标）
- 多声道音轨显示
- Tracker 模块的 order / pattern / row 视图

## 当前测试版

- 占位面板用 C# 构建（无 XAML，可在 macOS / Linux / Windows 用 .NET 8 SDK 交叉编译）
- 跟随 QuickLook 应用主题（深 / 浅色，与 Photo Pro 相同的检测方式）
- 多语言界面：`Translations.config` 覆盖 QuickLook 全部 29 种语言块，简体中文、繁體中文与 English 为维护语言
- 设置通过 QuickLook 的 `SettingHelper` 按插件域保存
- 安装包：`QuickLook.Plugin.AudioPro-0.1.0-beta.1.qlplugin`（通过 QuickLook 插件安装器安装）

## 安装

1. 打开 [Releases](https://github.com/Chenghao999/quicklook-photo-pro/releases)，下载 `QuickLook.Plugin.AudioPro-0.1.0-beta.1.qlplugin`。
2. 通过 QuickLook 插件安装器安装，然后退出并重启 QuickLook。

**手动安装**：把 `QuickLook.Plugin.AudioPro-0.1.0-beta.1.zip` 解压到 QuickLook 插件目录（`%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.AudioPro\`，便携版为 `UserData\QuickLook.Plugin\QuickLook.Plugin.AudioPro\`），然后重启 QuickLook。

## 构建与打包

```bash
dotnet build src/QuickLook.Plugin.AudioPro/QuickLook.Plugin.AudioPro.csproj -c Release
./packaging/pack.sh --plugin audio
# → artifacts/QuickLook.Plugin.AudioPro-0.1.0-beta.1.qlplugin 与 .zip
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
