# 后续修改计划 · 接下来要改什么

[English](ROADMAP.md) | **简体中文**

## P0 — 首个测试版（0.1.0-beta.1）— 当前

- [x] 工程骨架（`QuickLook.Plugin.VideoPro`）、共享 `MediaPreview.Core`、打包（`pack.sh --plugin video`）
- [x] 格式路由覆盖 QuickLook 内置 VideoViewer、VideoConMiniaturas、AlphaVideoViewer 与 SphereViewer 所支持的容器；`.ts` / `.mts` 校验 MPEG-TS 同步字节；`.lrv` 仍归 Photo Pro
- [x] 29 语言 `Translations.config`、`UiTheme`（深 / 浅色）、`PluginSettings`、中英文 README 与文档（`SUPPORT`、`TESTING`、`ROADMAP`）
- [ ] Windows 实机验证测试版安装包（安装、格式接管、主题、多语言）

## P1 — 播放与元数据面板（必需能力）

### 播放

- [ ] 在 QuickLook 内播放视频（使用系统 / 内置解码器，解码失败时优雅回退）
- [ ] **倍速播放**：0.5× – 4×，慢放与快进，可恢复 1×
- [ ] 播放 / 暂停、拖动进度条实时预览画面、音量 / 静音
- [ ] 逐帧前进 / 后退与时间显示
- [ ] 与 Photo Pro 一致的快捷键（空格、方向键、`H` 开关信息面板）

### 元数据面板（默认显示）

- [ ] 打开视频时**默认显示面板**；**`H` 键或按钮隐藏 / 显示**，状态通过 QuickLook 的 `SettingHelper` 记住；隐藏后随时可以再次打开显示
- [ ] 格式与容器、视频编码 / Profile / Level、宽 × 高、宽高比、帧率（CFR / VFR）、码率、时长、旋转、位深、色度抽样、色彩空间、HDR 格式（HDR10 / HLG / Dolby Vision）、编码器标签
- [ ] **多音轨**：列出全部音轨的编码、声道 / 声道布局、采样率、码率与语言；可切换当前音轨
- [ ] **字幕**：内嵌字幕轨 + **自动挂载外部字幕**（同目录同名的 `.srt`、`.ass`、`.ssa`、`.vtt`，也支持 `movie.zh.srt` 这类带语言后缀的文件名）；**选择字幕轨 / 语言**、开关字幕、基础样式、文本编码识别（UTF-8 / UTF-16 / GBK / Big5 等）
- [ ] **直方图**：当前视频帧的直方图（RGB + 亮度 / 仅亮度），像 Photo Pro 一样画在面板里，可切换颜色模式
- [ ] **地理位置**：GPS 坐标 + 离线逆地理编码地名（国家 / 省州 / 城市 / 区），与 Photo Pro 使用同一 GeoNames 数据集；地名英文，中文界面按 Photo Pro 的地名规则显示中文
- [ ] 相机 / 手机型号、创建时间、时码及其他容器标签

### 性能与多线程调度

- [ ] 解码、元数据解析、直方图计算与字幕解析全部放在界面线程之外
- [ ] 独立工作并行执行：帧直方图 / 缩略图分析、字幕解码、邻近文件预取
- [ ] 可用时启用硬件加速解码；4K / 10-bit 流畅播放
- [ ] 结果缓存，重新打开同一视频可立即显示

## P2 — 格式深度与播放增强

- [ ] 透明通道视频（Alpha/RGB 拼接 MP4 / MOV / M4V、腾讯 VAP 元数据）
- [ ] 进度条悬停缩略图与拖动实时预览（参考 VideoConMiniaturas）
- [ ] HDR 色调映射、8K 与 VFR 文件；AV1 / HEVC / VP9 细节完善
- [ ] 播放功能完成后从 Photo Pro 迁入 360° 全景视频（`.insv`、`.lrv`）
- [ ] 同文件夹上一张 / 下一张切换（参考 PlaylistNav）
- [ ] 字幕位置 / 字号 / 描边选项

## P3 — 打磨、多语言与一致性

- [ ] 29 语言 `Translations.config` 的母语者校对
- [ ] Windows 实机测试矩阵（见 [TESTING.zh-CN.md](TESTING.zh-CN.md)）
- [ ] 中英文 README / SUPPORT / TESTING / ROADMAP 的格式与结构与 Photo Pro 保持一致

## 非目标

- 网络请求、遥测、在线字幕下载或在线查询。
- 修改原始视频文件。
- 替代 QuickLook 自身的设置窗口。
