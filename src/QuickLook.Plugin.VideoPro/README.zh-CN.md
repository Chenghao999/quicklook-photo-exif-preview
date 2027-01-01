# Video Pro

[English](README.md) | **简体中文**

**Video Pro** 是 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 插件系列（Photo Pro · Video Pro · Audio Pro）中的视频插件。

[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](../../LICENSE)
[![Host](https://img.shields.io/badge/host-QuickLook%204.6.0-blue)](https://github.com/QL-Win/QuickLook)
[![Status](https://img.shields.io/badge/status-0.1.0--beta.1-orange)](https://github.com/Chenghao999/quicklook-photo-exif-preview/releases)

> **状态：首个测试版（项目骨架）。** 工程、打包、多语言与格式路由已就绪；视频播放与元数据面板尚未实现，目前预览会显示占位页。此版本仅用于验证接管、主题与多语言。

## 文档

- [支持说明](docs/SUPPORT.zh-CN.md) — 格式、平台与限制
- [测试计划](docs/TESTING.zh-CN.md) — 已验证内容与 Windows 测试清单
- [后续修改计划](docs/ROADMAP.zh-CN.md) — 接下来要改什么
- [参与贡献](../../CONTRIBUTING.zh-CN.md) — 如何反馈问题与提交修改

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

## 计划功能

- 在 QuickLook 内播放视频（使用系统 / 内置解码器，解码失败时优雅回退）
- **倍速播放**（慢放 / 快进）
- **默认显示元数据面板**：格式与容器、视频编码与 Profile、分辨率、帧率、码率、时长、旋转、HDR 格式、音轨（编码、声道、采样率、语言）
- **显示 / 隐藏信息面板**（`H` 键或按钮，交互与 Photo Pro 一致），选择通过 `SettingHelper` 记住
- **直方图**：当前视频帧的直方图（RGB + 亮度 / 仅亮度），像 Photo Pro 一样画在面板里
- **地理位置**：GPS 坐标 + 离线逆地理编码地名（国家 / 省州 / 城市 / 区），与 Photo Pro 使用同一数据集
- **外部字幕**：自动加载与视频同目录、同名的字幕文件（`.srt`、`.ass`、`.ssa`、`.vtt`）以及内嵌字幕轨，并可**选择字幕轨 / 语言**
- 逐帧步进、时码、创建时间、相机 / 手机型号

后续：

- 可用时启用硬件加速解码；4K / 10-bit / HDR 播放
- 悬停缩略图与拖动进度条实时预览画面
- 透明通道视频（Alpha/RGB 拼接 MP4 / MOV / M4V、腾讯 VAP）
- 播放功能完成后从 Photo Pro 迁入 360° 全景视频（`.insv`、`.lrv`）

## 当前测试版

- 占位面板用 C# 构建（无 XAML，可在 macOS / Linux / Windows 用 .NET 8 SDK 交叉编译）
- 跟随 QuickLook 应用主题（深 / 浅色，与 Photo Pro 相同的检测方式）
- 多语言界面：`Translations.config` 覆盖 QuickLook 全部 29 种语言块，简体中文、繁體中文与 English 为维护语言
- 设置通过 QuickLook 的 `SettingHelper` 按插件域保存
- 安装包：`QuickLook.Plugin.VideoPro-0.1.0-beta.1.qlplugin`（通过 QuickLook 插件安装器安装）

## 安装

1. 打开 [Releases](https://github.com/Chenghao999/quicklook-photo-exif-preview/releases)，下载 `QuickLook.Plugin.VideoPro-0.1.0-beta.1.qlplugin`。
2. 通过 QuickLook 插件安装器安装，然后退出并重启 QuickLook。

**手动安装**：把 `QuickLook.Plugin.VideoPro-0.1.0-beta.1.zip` 解压到 QuickLook 插件目录（`%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.VideoPro\`，便携版为 `UserData\QuickLook.Plugin\QuickLook.Plugin.VideoPro\`），然后重启 QuickLook。

## 构建与打包

```bash
dotnet build src/QuickLook.Plugin.VideoPro/QuickLook.Plugin.VideoPro.csproj -c Release
./packaging/pack.sh --plugin video
# → artifacts/QuickLook.Plugin.VideoPro-0.1.0-beta.1.qlplugin 与 .zip
```

需要 .NET 8 SDK（见 `global.json`）。插件目标框架为 .NET Framework 4.6.2 WPF，面向 QuickLook 4.6.0。

## 项目结构

```
src/MediaPreview.Core/          与 Audio Pro 共享：格式判断、界面语言辅助
src/QuickLook.Plugin.VideoPro/  本插件（IViewer 入口、面板、UiText、UiTheme、PluginSettings、Translations.config、docs/）
packaging/videopro/             QuickLook 插件元数据（命名空间、版本、描述）
tests/MediaPreview.Tests/       共享核心的单元测试
```

## 许可证

GNU GPL v3.0，见仓库 [LICENSE](../../LICENSE)。参与贡献请阅读[贡献指南](../../CONTRIBUTING.zh-CN.md)。
