# Audio Pro

[English](README.md) | **简体中文**

**Audio Pro** 是 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 插件系列（Photo Pro · Video Pro · **Audio Pro**）中的音频插件。

> **状态：开发中（项目骨架）。** 工程、打包与多语言已搭好；音频播放、标签与元数据面板尚未实现，目前预览会显示占位页。请勿把此包当作成品安装。

## 计划功能

- 在 QuickLook 内播放音频，并在控件旁显示元数据面板
- 标签与技术信息：标题、艺术家、专辑、年份、流派、音轨号、时长、码率、采样率、位深、声道
- 内嵌封面、歌词、波形 / 频谱视图（后续）
- 与 Photo Pro 一致的交互：信息面板可开关（`H`），设置通过 QuickLook 的 `SettingHelper` 持久化

## 当前骨架

- 插件优先级 **20**（高于 QuickLook 内置 `VideoViewer` 的 −3，后者也负责音频播放）
- 接管 `MediaPreview.Core/MediaFormats.cs` 中的音频扩展名（MP3、FLAC、WAV、AAC、M4A、OGG、OPUS、WMA、AIFF、MIDI 等）
- 占位面板用 C# 构建（无 XAML，可在 macOS / Linux / Windows 用 .NET 8 SDK 交叉编译）
- 多语言界面：`Translations.config` 覆盖 QuickLook 全部 29 种语言块（English、简体中文、繁體中文为维护语言，其余语言暂用英文，等待翻译）
- 版本 0.1.0，安装包 `QuickLook.Plugin.AudioPro-0.1.0.qlplugin`

## 构建与打包

```bash
dotnet build src/QuickLook.Plugin.AudioPro/QuickLook.Plugin.AudioPro.csproj -c Release
./packaging/pack.sh --plugin audio
# → artifacts/QuickLook.Plugin.AudioPro-<版本>.qlplugin 与 .zip
```

需要 .NET 8 SDK（见 `global.json`）。插件目标框架为 .NET Framework 4.6.2 WPF，面向 QuickLook 4.6.0。

## 项目结构

```
src/MediaPreview.Core/          与 Video Pro 共享：格式判断、界面语言辅助
src/QuickLook.Plugin.AudioPro/  本插件（IViewer 入口、面板、Translations.config）
packaging/audiopro/             QuickLook 插件元数据（命名空间、版本、描述）
tests/MediaPreview.Tests/       共享核心的单元测试
```

## 许可证

GNU GPL v3.0，见仓库 [LICENSE](../../LICENSE)。参与贡献请阅读[贡献指南](../../CONTRIBUTING.zh-CN.md)。
