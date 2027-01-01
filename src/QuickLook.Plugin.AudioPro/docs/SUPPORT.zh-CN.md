# 支持说明 · Audio Pro

[English](SUPPORT.md) | **简体中文**

## 1. 范围

Audio Pro 是 Windows 上 QuickLook 的音频查看插件，属于 QuickLook Pro 系列（Photo Pro · Audio Pro · Video Pro）。

## 2. 平台与宿主

| 项目 | 值 |
| --- | --- |
| 宿主 | Windows 10 / 11 上的 QuickLook 4.6.0（x64、x86、ARM64） |
| 框架 | .NET Framework 4.6.2 WPF，界面用 C# 构建（无 XAML） |
| 插件优先级 | 20（高于QuickLook 内置 `VideoViewer`（优先级 −3，它也负责音频播放）） |
| 网络 | 无；插件完全离线 |
| 原文件 | 从不修改 |

## 3. 支持的格式

| 类别 | 扩展名 |
| --- | --- |
| 常见音乐 | `.mp3`、`.flac`、`.wav`、`.aac`、`.m4a`、`.m4b` |
| Vorbis / Opus | `.ogg`、`.oga`、`.opus`、`.spx` |
| 其他无损 / 有损 | `.wma`、`.ape`、`.alac`、`.wv`、`.mpc`、`.tta`、`.tak` |
| PCM / 容器音频 | `.aif`、`.aiff`、`.aifc`、`.caf`、`.au`、`.snd`、`.voc` |
| 环绕声 / 影院 | `.ac3`、`.eac3`、`.dts`、`.mp2`、`.mka` |
| MIDI / Tracker 模块 | `.mid`、`.midi`、`.mod`、`.s3m`、`.xm`、`.it`、`.669`、`.stm`、`.mtm` |
| DSD | `.dsf`、`.dff` |

## 4. 元数据面板内容（计划）

- 在 QuickLook 内播放音频，提供简洁的播放控件（播放 / 暂停 / 进度 / 音量）
- 标签与技术信息：标题、艺术家、专辑、年份、流派、音轨号、时长、码率、采样率、位深、声道
- 内嵌封面与歌词
- 与 Photo Pro 一致的交互：信息面板可开关（`H`），设置通过 QuickLook 的 `SettingHelper` 持久化

## 5. 未覆盖的 QuickLook 宿主功能

- QuickLook 自身设置窗口；插件偏好通过 `SettingHelper` 保存在 `QuickLook.Plugin.AudioPro` 域下。

## 6. 不支持（已知限制）

- 本测试版尚未实现播放、标签与元数据面板，只显示占位面板
- 不在白名单内的扩展名不会被接管（交还 QuickLook）
- 暂无内容探测：目前仅按扩展名接管
- 不联网、无遥测；不会修改原始音频文件

## 7. 性能与多核调度

解析与解码将在界面线程之外执行。当前测试版同步显示占位面板。
