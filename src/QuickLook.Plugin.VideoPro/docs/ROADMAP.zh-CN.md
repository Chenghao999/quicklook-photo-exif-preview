# 后续修改计划 · 接下来要改什么

[English](ROADMAP.md) | **简体中文**

## P0 — 首个测试版（0.1.0-beta.1）— 当前

- [x] 工程骨架（`QuickLook.Plugin.VideoPro`）、共享 `MediaPreview.Core`、打包（`pack.sh --plugin video`）
- [x] 覆盖其他 QuickLook 媒体插件所支持容器的格式白名单
- [x] 29 语言 `Translations.config`、`UiTheme`、`PluginSettings`、中英文 README 与文档
- [ ] Windows 实机验证测试版安装包（安装、格式接管、主题、多语言）

## P1 — 播放与元数据面板

- 在 QuickLook 内播放视频（使用系统 / 内置解码器，解码失败时优雅回退）
- 画面一侧的元数据面板：容器、视频编码与 Profile、分辨率、帧率、码率、时长、旋转、HDR 格式
- 音轨（编码、声道、采样率、语言）、字幕轨、时码、创建时间、相机 / 手机型号、GPS
- 逐帧步进、拖动预览，以及与 Photo Pro 一致的 `H` 面板开关与 `SettingHelper` 持久化

## P2 — 深度与打磨

- 可用时启用硬件加速解码；4K / 10-bit / HDR 播放
- 悬停缩略图与拖动进度条实时预览画面
- 透明通道视频（Alpha/RGB 拼接 MP4 / MOV / M4V、腾讯 VAP）
- 播放功能完成后从 Photo Pro 迁入 360° 全景视频（`.insv`、`.lrv`）

## 非目标

- 网络请求、遥测或在线查询。
- 修改原始视频文件。
- 替代 QuickLook 自身的设置窗口。
