# Video Pro

[English](README.md) | **简体中文**

**Video Pro** 是 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 插件系列（Photo Pro · **Video Pro** · Audio Pro）中的视频插件。

> **状态：开发中（项目骨架）。** 工程、打包与多语言已搭好；视频播放与元数据面板尚未实现，目前预览会被显示为占位页。请勿把此包当作成品安装。

## 计划功能

- 在 QuickLook 内播放视频，并在画面一侧显示元数据面板
- 容器 / 编码信息、分辨率、帧率、码率、时长、旋转、HDR 格式
- 音轨、字幕轨、时码、创建时间、相机 / 手机型号、GPS
- 与 Photo Pro 一致的交互：信息面板可开关（`H`），设置通过 QuickLook 的 `SettingHelper` 持久化

## 当前骨架

- 插件优先级 **20**（高于 QuickLook 内置 `VideoViewer` 的 −3）
- 接管 `MediaPreview.Core/MediaFormats.cs` 中的视频扩展名（MP4、MOV、MKV、AVI、WebM、MTS、INSV 等）；`.lrv` 360° 代理仍归 Photo Pro
- 占位面板用 C# 构建（无 XAML，可在 macOS / Linux / Windows 用 .NET 8 SDK 交叉编译）
- 多语言界面：`Translations.config` 覆盖 QuickLook 全部 29 种语言块（English、简体中文、繁體中文为维护语言，其余语言暂用英文，等待翻译）
- 版本 0.1.0，安装包 `QuickLook.Plugin.VideoPro-0.1.0.qlplugin`

## 构建与打包

```bash
dotnet build src/QuickLook.Plugin.VideoPro/QuickLook.Plugin.VideoPro.csproj -c Release
./packaging/pack.sh --plugin video
# → artifacts/QuickLook.Plugin.VideoPro-<版本>.qlplugin 与 .zip
```

需要 .NET 8 SDK（见 `global.json`）。插件目标框架为 .NET Framework 4.6.2 WPF，面向 QuickLook 4.6.0。

## 项目结构

```
src/MediaPreview.Core/          与 Audio Pro 共享：格式判断、界面语言辅助
src/QuickLook.Plugin.VideoPro/  本插件（IViewer 入口、面板、Translations.config）
packaging/videopro/             QuickLook 插件元数据（命名空间、版本、描述）
tests/MediaPreview.Tests/       共享核心的单元测试
```

## 许可证

GNU GPL v3.0，见仓库 [LICENSE](../../LICENSE)。参与贡献请阅读[贡献指南](../../CONTRIBUTING.zh-CN.md)。
