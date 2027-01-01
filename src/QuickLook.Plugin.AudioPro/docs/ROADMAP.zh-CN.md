# 后续修改计划 · 接下来要改什么

[English](ROADMAP.md) | **简体中文**

## P0 — 首个测试版（0.1.0-beta.1）— 当前

- [x] 工程骨架（`QuickLook.Plugin.AudioPro`）、共享 `MediaPreview.Core`、打包（`pack.sh --plugin audio`）
- [x] 格式路由覆盖 QuickLook 内置 VideoViewer、AudioViewer 与 TrackerPlayer 所支持的格式
- [x] 29 语言 `Translations.config`、`UiTheme`（深 / 浅色）、`PluginSettings`、中英文 README 与文档（`SUPPORT`、`TESTING`、`ROADMAP`）
- [ ] Windows 实机验证测试版安装包（安装、格式接管、主题、多语言）

## P1 — 播放与元数据面板（必需能力）

### 播放

- [x] 在 QuickLook 内播放音频，提供简洁的播放控件：播放 / 暂停、进度、音量 / 静音
- [x] 适用时支持倍速播放，快捷键与 Photo Pro 保持一致
- [x] **多声道**输出：通过系统音频设备播放，遇到不支持的声道布局时回退为混音
- [ ] 无缝播放 / 循环控制，方便反复试听

### 元数据面板（默认显示）

- [x] 打开音频文件时**默认显示面板**；**`H` 键或按钮隐藏 / 显示**，状态通过 QuickLook 的 `SettingHelper` 记住；隐藏后随时可以再次打开显示
- [x] 基础标签：标题、艺术家、专辑、专辑艺术家、年份、流派、音轨号 / 碟号、作曲、备注
- [x] 技术信息：容器 / 编码、码率、采样率、位深、声道 / 布局、时长、文件大小
- [x] **封面**：文件内嵌封面，以及同目录的 `cover.jpg` / `folder.jpg`
- [x] **歌词**：标签内嵌歌词，以及**自动挂载同目录同名外部 `.lrc`**；存在多语言译本时可选择歌词语言
- [x] **单文件多音轨**（如 `.mka`）：列出每条音轨的编码、声道、采样率与语言，可切换当前音轨
- [ ] **外部文本文件**按同名自动关联（`.lrc`、`.cue`、`.srt`）；文本编码识别（UTF-8 / UTF-16 / GBK / Big5 等）

### 性能与多线程调度

- [ ] 解码、标签解析、波形与频谱计算全部放在界面线程之外
- [ ] 独立工作并行执行：标签读取、封面解码、波形 / 频谱分析、邻近文件预取
- [ ] 结果缓存，重新打开同一音频文件可立即显示

## P2 — 分析视图与格式深度

- [ ] 带播放头与纵向缩放的波形图
- [ ] 线性 / 对数 / mel 频谱图（含频率、时间坐标、色条与悬停读数）
- [ ] Tracker 模块的 order / pattern / row 视图（`mod`、`s3m`、`xm`、`it`、`669`、`stm`、`mtm`）
- [ ] 环绕声 / 影院格式（AC3 / EAC3 / DTS / MKA）的多声道音轨显示
- [ ] ReplayGain / 综合响度显示

## P3 — 打磨、多语言与一致性

- [ ] 29 语言 `Translations.config` 的母语者校对
- [ ] Windows 实机测试矩阵（见 [TESTING.zh-CN.md](TESTING.zh-CN.md)）
- [ ] 中英文 README / SUPPORT / TESTING / ROADMAP 的格式与结构与 Photo Pro 保持一致

## 非目标

- 网络请求、遥测、在线歌词或封面查询。
- 修改原始音频文件。
- 替代 QuickLook 自身的设置窗口。
