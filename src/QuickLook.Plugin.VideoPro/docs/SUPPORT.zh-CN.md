# 支持说明 · Video Pro

[English](SUPPORT.md) | **简体中文**

## 1. 范围

Video Pro 是 Windows 上 QuickLook 的视频查看插件，属于 QuickLook Pro 系列（Photo Pro · Video Pro · Audio Pro）。

## 2. 平台与宿主

| 项目 | 值 |
| --- | --- |
| 宿主 | Windows 10 / 11 上的 QuickLook 4.6.0（x64、x86、ARM64） |
| 框架 | .NET Framework 4.6.2 WPF，界面用 C# 构建（无 XAML） |
| 插件优先级 | 20（高于QuickLook 内置 `VideoViewer`（优先级 −3）） |
| 网络 | 无；插件完全离线 |
| 原文件 | 从不修改 |

## 3. 支持的格式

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

## 4. 元数据面板内容

- 格式与容器、视频编码与 Profile、分辨率、帧率、码率、时长、旋转、HDR 格式
- 音轨：编码、声道、采样率、语言
- 字幕轨：内嵌字幕与外部字幕文件；字幕轨 / 语言选择
- 时码、创建时间、相机 / 手机型号
- 地理位置：GPS 坐标与离线逆地理编码地名（国家 / 省州 / 城市 / 区）
- 当前视频帧的直方图（RGB + 亮度或仅亮度）
- 倍速播放、逐帧步进与拖动预览
- 面板默认显示，`H` 键切换，状态通过 `SettingHelper` 记住

## 5. 未覆盖的 QuickLook 宿主功能

- QuickLook 自身设置窗口；插件偏好通过 `SettingHelper` 保存在 `QuickLook.Plugin.VideoPro` 域下。

## 6. 不支持（已知限制）

- GPS 位置标签使用与 Photo Pro 相同的 GeoNames 数据集离线解析为地名（国家 / 省州 / 城市 / 区）；没有位置标签的文件显示 —
- 不在白名单内的扩展名不会被接管（交还 QuickLook）
- `.lrv` 360° 代理文件仍由 Photo Pro 处理
- `.ts` / `.mts` 仅在检测到 MPEG-TS 同步字节时接管，不会误抢 TypeScript 源码文件
- 不联网、无遥测；不会修改原始视频文件

## 7. 性能与多核调度

播放由 LibVLC 在原生线程中执行（可用时启用硬件加速）；MediaInfo 解析在界面线程之外执行；直方图截图异步获取。
