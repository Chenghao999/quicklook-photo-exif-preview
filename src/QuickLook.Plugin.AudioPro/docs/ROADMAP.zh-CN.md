# 后续修改计划 · 接下来要改什么

[English](ROADMAP.md) | **简体中文**

## P0 — 首个测试版（0.1.0-beta.1）— 当前

- [x] 工程骨架（`QuickLook.Plugin.AudioPro`）、共享 `MediaPreview.Core`、打包（`pack.sh --plugin audio`）
- [x] 覆盖其他 QuickLook 媒体插件所支持容器的格式白名单
- [x] 29 语言 `Translations.config`、`UiTheme`、`PluginSettings`、中英文 README 与文档
- [ ] Windows 实机验证测试版安装包（安装、格式接管、主题、多语言）

## P1 — 播放与元数据面板

- 在 QuickLook 内播放音频，提供简洁的播放控件（播放 / 暂停 / 进度 / 音量）
- 标签与技术信息：标题、艺术家、专辑、年份、流派、音轨号、时长、码率、采样率、位深、声道
- 内嵌封面与歌词
- 与 Photo Pro 一致的交互：信息面板可开关（`H`），设置通过 QuickLook 的 `SettingHelper` 持久化

## P2 — 深度与打磨

- 带播放头与纵向缩放的波形图
- 线性 / 对数 / mel 频谱图（含频率、时间坐标）
- 多声道音轨显示
- Tracker 模块的 order / pattern / row 视图

## 非目标

- 网络请求、遥测或在线查询。
- 修改原始音频文件。
- 替代 QuickLook 自身的设置窗口。
