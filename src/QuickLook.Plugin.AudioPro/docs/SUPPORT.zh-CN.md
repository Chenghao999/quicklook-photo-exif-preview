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

## 4. 元数据面板内容

- 面板默认显示，`H` 键切换，状态通过 `SettingHelper` 记住
- 基础标签：标题、艺术家、专辑、专辑艺术家、年份、流派、音轨号 / 碟号、作曲、备注
- 技术信息：容器 / 编码、码率、采样率、位深、声道 / 布局、时长、文件大小
- 封面（内嵌与 `cover.jpg` / `folder.jpg`）与歌词（内嵌与外部 `.lrc`，可选语言）
- 单文件多音轨（`.mka`）：音轨列表、语言与切换
- 按同名自动关联外部文本文件（`.lrc`、`.cue`、`.srt`）并识别编码
- 多声道输出与混音回退；波形与频谱视图在后续版本加入

## 5. 未覆盖的 QuickLook 宿主功能

- QuickLook 自身设置窗口；插件偏好通过 `SettingHelper` 保存在 `QuickLook.Plugin.AudioPro` 域下。

## 6. 不支持（已知限制）

- 不在白名单内的扩展名不会被接管（交还 QuickLook）
- 暂无内容探测：目前仅按扩展名接管
- 外部 `.cue` / `.srt` 关联与波形 / 频谱视图在后续版本加入
- 不联网、无遥测；不会修改原始音频文件

## 7. 性能与多核调度

解析与解码将在界面线程之外执行。当前测试版同步显示占位面板。
