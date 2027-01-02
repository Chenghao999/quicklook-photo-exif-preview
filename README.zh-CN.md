# Photo Pro

[English](README.md) | **简体中文**

一款给 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 用的照片预览插件：**按空格就能看照片（包括各品牌 RAW），并在右侧面板完整展示 EXIF 拍摄信息。** Sony Alpha 7 V（ILCE-7M5）ARW 已用真实样片验证。

[![Release](https://img.shields.io/github/v/release/Chenghao999/quicklook-photo-pro?label=release&color=blue)](https://github.com/Chenghao999/quicklook-photo-pro/releases)
[![Downloads](https://img.shields.io/github/downloads/Chenghao999/quicklook-photo-pro/total?label=downloads&color=brightgreen)](https://github.com/Chenghao999/quicklook-photo-pro/releases)
[![GitHub stars](https://img.shields.io/github/stars/Chenghao999/quicklook-photo-pro.svg)](https://github.com/Chenghao999/quicklook-photo-pro/stargazers)
[![License](https://img.shields.io/badge/license-GPLv3-blue.svg)](LICENSE)
[![Build](https://github.com/Chenghao999/quicklook-photo-pro/actions/workflows/build.yml/badge.svg)](https://github.com/Chenghao999/quicklook-photo-pro/actions/workflows/build.yml)

[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64%20%7C%20x86%20%7C%20ARM64-0078D6?logo=windows&logoColor=white)](https://learn.microsoft.com/windows/)
[![UI languages](https://img.shields.io/badge/UI%20languages-29%20(QuickLook)-blue)](https://github.com/Chenghao999/quicklook-photo-pro/blob/main/README.zh-CN.md#多语言与-quicklook-覆盖范围)
[![Formats](https://img.shields.io/badge/formats-RAW%20%2B%20JPEG%20%2F%20PNG%20%2F%20HEIC%20%2F%20AVIF-informational)](https://github.com/Chenghao999/quicklook-photo-pro/blob/main/README.zh-CN.md#支持的格式)

## 文档

- [支持说明](docs/SUPPORT.zh-CN.md) — 完整支持矩阵、RAW 预览管线、EXIF 字段、平台要求与限制
- [测试计划](docs/TESTING.zh-CN.md) — 已验证内容、Windows 测试矩阵、多语言检查与发布回归清单
- [后续修改计划](docs/ROADMAP.zh-CN.md) — 接下来要改什么，包括与 QuickLook 自身 `Translations.config` 多语言机制的对齐
- [参与贡献](CONTRIBUTING.zh-CN.md) — 如何反馈问题、提供照片样片和提交修改，以及每项修改需要满足的条件

## 其他 QuickLook 插件

想找更多功能？可以浏览社区维护的 [QuickLook Available Plugins Wiki](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins)——里面收录了许多其他优秀的插件（Office 文档、压缩包、CAD、代码、字幕等），欢迎大家按需选择。

## QuickLook Pro 系列

| 插件 | 状态 | 功能 |
| --- | --- | --- |
| **Photo Pro**（本页） | v4.1.0-beta.3 | 照片与相机 RAW 预览 + 完整 EXIF 信息面板；只读预览 Photoshop、Illustrator、Lightroom、Krita、Sketch 工程文件 |
| [Video Pro](https://github.com/Chenghao999/quicklook-video-pro/blob/main/README.zh-CN.md) | 0.1.0-beta.2 | 视频播放（LibVLC）、元数据面板、倍速播放、帧直方图、SRT/ASS/SSA/VTT 字幕、多音轨切换、离线 GPS 地名 |
| [Audio Pro](https://github.com/Chenghao999/quicklook-audio-pro/blob/main/README.zh-CN.md) | 0.1.0-beta.2 | 音频播放（LibVLC）、标签、封面、LRC 歌词高亮、多音轨切换、倍速播放 |

---

## 作者的话

我是一个摄影爱好者，现在用的相机是 **Sony Alpha 7 V（ILCE-7M5）**。因为我每天都在用它拍、也在用它测，所以它的 ARW 是我能保证 100% 没问题的：每个版本都拿真实的 Alpha 7 V 文件实测，预览、信息面板、评星、缓存、整文件夹翻看这一整套流程我自己都在用。

我的需求其实很简单：在资源管理器里翻照片，按一下空格就能快速看一眼。Windows 和 QuickLook 本身并不支持相机 RAW 的预览；平时想看一眼快门、光圈、ISO、镜头这些拍摄信息也很麻烦——要么打开修图软件，要么去翻文件属性。QuickLook 自带的 Image Viewer 也只是把图画出来，看不到拍摄参数，对 Alpha 7 V 这种新机身的 ARW 支持也不够理想：缩略图偏小、画面尺寸不对，或者干脆打不开。这些都不符合「按空格、快速扫一眼」的习惯。

所以我做了这个插件：**按空格就能预览照片和各种相机 RAW，右侧面板同时展示关键拍摄参数和完整 EXIF 信息**，不用离开资源管理器，也不用为了查一个参数再去开修图软件。除了图片本身，面板里还能直接查看：

- **关键参数**：等效 35mm 焦距 + 光圈，快门 + ISO（顶部固定的 2 × 2 参数卡片）；
- **拍摄参数**：曝光补偿、曝光程序 / 曝光模式、测光模式、闪光灯、白平衡、焦距、最大光圈、对比度 / 饱和度 / 锐度等；
- **器材**：相机、镜头、镜头规格、镜头 / 机身序列号；
- **图像与文件**：图像尺寸、位深、RAW 压缩格式、色彩空间与 ICC 配置文件、方向、固件版本、文件格式与大小；
- **时间、位置与署名**：拍摄 / 数字化 / 修改时间与时区；有 GPS 时显示经纬度与海拔，并根据坐标离线解析出**地名**（国家 / 省州 / 城市 / 区或街区）——默认英文；中文界面下**国家与省/州一级行政区显示中文**，中国大陆与港澳台显示中文地名（港澳台按大陆官方命名），其他国家的城市与区 / 街道保留英文（原因见[地名的汉化范围与理由](#地名的汉化范围与理由)）；作者、版权、图像描述与用户注释；
- **星级评分**：来自 XMP 的 `xmp:Rating`（Lightroom 风格的 `.xmp` 附件或文件内嵌 XMP），显示在面板和照片左上角，可按 `Ctrl` + `0`–`5` 或点击星星修改，改动保存到 `.xmp` 附件；
- **更多元数据**：Sony 数字 Lens ID → 镜头名映射（缺少 `LensModel` 时使用，并在「器材」中显示 Lens ID）；**IPTC** 分组（标题、提要、说明、关键词、作者 / 署名、作者头衔、鸣谢、来源机构、版权声明、创作日期、国家 / 省州 / 城市）；GPS 拍摄方向、目标纬度 / 经度 / 方位 / 距离、轨迹方向与速度（标注真北 / 磁北与 km/h、mph、kn 单位）；
- **全部 EXIF 标签**：可展开查看文件里的每一个标签。

Sony ARW 和其他品牌的 RAW 走同一套预览管线（见[支持的格式](#支持的格式)）。这个插件首先是为我自己做的，也希望它能帮到有同样需求的人——就在 QuickLook 里快速预览、顺手把拍摄信息看全。

**非常欢迎一起来完善它！** 如果你也有同样的需求，欢迎提供更多图片样本（其他机型、其他品牌的 RAW / HEIC / JPEG 都可以），协助扩展更多格式，提出更好的建议，或者直接参与进来，一起把它做得更好——参与前请先阅读[参与贡献指南](CONTRIBUTING.zh-CN.md)，欢迎更多摄影爱好者加入！

> ⭐ **如果这个插件对你有帮助，欢迎给项目点个 Star，让更多用 QuickLook 看 RAW 的人看到它。** 也欢迎提供**测试样片**（其他机型 / 品牌 RAW、HEIC、JPEG）与**反馈**（Bug、功能建议、翻译修正、新机型支持）——样片和反馈能让支持列表更准确，也能帮助更多人。

## 功能特性

- **按空格即看**：在资源管理器里按空格就能预览照片——支持 JPEG、PNG、TIFF、BMP、GIF、WebP、HEIC/HEIF、AVIF，以及 Sony、Canon、Nikon、Fujifilm、Panasonic、Olympus/OM System、Pentax、Samsung、Leica、Hasselblad、Phase One/Leaf/Mamiya、Epson、Minolta、Kodak 的 RAW 和 DNG。
- **设计工程文件（只读）**：支持 Photoshop `.psd` / `.psb` / `.psdt`（解码合并后的合成图像，并显示颜色模式、位深、通道数、图层数、分辨率、ICC 配置文件和 XMP 标题 / 作者 / 版权）、以 PDF 兼容方式保存的 Illustrator `.ai`（XMP 元数据，文件中内嵌 JPEG 时显示最大的一张）、Krita `.kra` 与 Sketch `.sketch`（内嵌预览图），以及 Lightroom 目录 `.lrcat`（目录版本与照片 / 文件夹 / 收藏夹数量，没有图片）。工程文件不显示评分行、直方图、拍摄参数卡片和「没有 EXIF」提示，面板只列出文档信息。
- **顶部紧凑地址**：有 GPS 地名的照片在面板机型 / 镜头行上方直接显示一行紧凑地址，如 `中国 河南省 洛阳市 洛龙区`。
- **完整 EXIF 面板**：右侧面板先显示关键参数（等效 35mm 焦距、光圈、快门、ISO），再按「拍摄参数 / 器材 / 图像与文件 / 时间 / 位置（坐标与地名，中文界面下中国大陆与港澳台显示中文） / 作者与版权」分组列出，并可展开查看全部 EXIF 标签。
- **星级评分——查看与修改**：从 Lightroom 风格的 `.xmp` 附件或文件内嵌 XMP 读取评分（0–5），显示在面板和照片左上角；按 `Ctrl` + `0`–`5` 或点击星星即可打分，结果保存到照片旁的 `.xmp` 附件（绝不修改照片本身）。
- **Sony Alpha 7 V（ILCE-7M5）ARW**：直接从 ARW 容器读取相机写入的全尺寸内嵌 JPEG（7008 × 4672），14-bit 的 *Lossless Compressed RAW 2* 与 *Compressed RAW 2* 都能秒开，不用等传感器解码，也不依赖 LibRaw 是否支持新机型。
- **广泛的 RAW 支持**：其他机型走同一套分层管线——先取内嵌 JPEG，再回退 LibRaw（随包 LibRaw 0.21.1 与 **LibRaw 202611 快照**），最后 Windows WIC——包括 Canon CR3 的 JPEG / HEVC（HDR PQ）预览与 16-bit 线性 DNG 导出文件。
- **LibRaw 202611 快照**：支持 **Sony Alpha 7 V 的压缩 RAW 2（Compressed RAW 2）、HQ（ARW6）**，以及 **Nikon 高效率 / 高效率★ NEF**；实测机型包括 **Nikon Z50 II、Z5 II、Z8**。无法用 202611 快照解码时仍会回退相机内嵌 JPEG，并在面板提示。
- **方向正确、不装额外解码器**：完整应用 EXIF Orientation 1–8（含旋转与镜像）；HEIC/HEIF/AVIF 由随包的 libheif 解码，不可用时回退 Windows 解码器。
- **色彩管理**：读取内嵌 ICC 配置文件（如 iPhone 的 Display P3、相机的 Adobe RGB）或 EXIF 色彩空间标记（Adobe RGB / Interoperability Index R03），把宽色域预览转换到 sRGB 再显示，避免偏色、发灰；面板「图像与文件」显示 ICC 配置文件，来源徽标注明 `Display P3 → sRGB` 等。
- **翻看飞快**：最近看过的照片、解码位图和磁盘缓存都会保留，同文件夹的前后各两张会在后台预取，方向键连续翻看几乎无等待。
- **顺手的小操作**：按 `I` 隐藏 / 显示面板，按 `H` 显示 / 隐藏面板中机型与镜头下方的直方图（表头可切换「彩色」/「纯白」），按 `R` / `Shift+R` 顺时针 / 逆时针旋转预览 90°（`Ctrl+R` 重置，不修改文件），按 `1` 或 Ctrl + 滚轮缩放，放大后可拖动平移，还可以把窗口置顶，方便边看边操作。
- **多架构**：与官方 QuickLook 宿主目标一致，原生库按架构分目录随包提供 **x64、x86 与 ARM64** 三套（`libraw23/{x64,x86,arm64}`、`libheif/{x64,x86,arm64}`），加载器按当前进程架构选择对应目录。
- **360° 全景**：内置 360° 照片/视频查看（借鉴并集成 QuickLook.Plugin.SphereViewer，WebView2 + Photo Sphere Viewer/three.js）：XMP `GPano:ProjectionType=equirectangular` 的 JPG/JPEG 自动以球面显示；支持 Insta360 `.insp`（双鱼眼照片）与 `.lrv` / `.insv`（全景视频，`.insv` 使用同名 `.lrv` 代理）并可用相机 IMU 数据保持地平线水平；拖动环视、滚轮缩放、方向键旋转、`Esc` 返回平面。插件 Priority 提到 30，无需再装 SphereViewer。
- **HDR HEIC**：支持 HDR HEIC —— 主图带 PQ / HLG 时按 BT.2408（203 nit 参考白 + 高光滚降）色调映射到 SDR；iPhone 的 Apple HDR gain map 照片显示其 SDR 基础图（SDR 显示下的正确渲染），并在面板显示 `HDR 元数据`（如 `HDR gain map · 5.301× headroom`）与来源徽标标注。
- **深色 / 浅色主题**：跟随 QuickLook 自身主题（自动 / 浅色 / 深色）或 Windows 应用主题，自动切换图片区、EXIF 面板、徽标与直方图的深色 / 白色配色。
- **多语言界面**：随包 `Translations.config` 覆盖 QuickLook 全部 29 种语言块，经 QuickLook.Common `TranslationHelper` 读取；简体中文、繁體中文、English 为源码翻译，其余 26 种为完整机器翻译（欢迎修正）。跟随 Windows 显示语言，中文 Windows 保留回退检测。

## 支持的格式

照片按扩展名路由到对应的解码器；所有 RAW 共用同一套分层预览管线。每种格式与解码细节的完整矩阵见[支持说明](docs/SUPPORT.zh-CN.md)。

### 相机 RAW

| 品牌 | 扩展名 |
| --- | --- |
| **Sony** | `.arw` `.sr2` `.srf` |
| **Canon** | `.cr2` `.cr3` `.crw` |
| **Nikon** | `.nef` `.nrw` |
| **Fujifilm** | `.raf` |
| **Panasonic** | `.rw2` `.raw` |
| **Olympus / OM System** | `.orf` |
| **Pentax · Samsung · Leica** | `.pef` · `.srw` · `.rwl` |
| **Hasselblad · Phase One / Leaf / Mamiya** | `.3fr` `.fff` · `.iiq` `.mos` `.mef` |
| **Epson · Minolta · Kodak** | `.erf` · `.mrw` · `.dcr` `.kdc` |
| **DNG**（Adobe、Apple、手机厂商、LUMEN RAW…） | `.dng`（含 16-bit 线性 RGB DNG） |

已用真实文件验证：**Sony Alpha 7 V（ILCE-7M5）ARW**（14-bit、*Lossless Compressed RAW 2* 与 *Compressed RAW 2*、全尺寸 7008 × 4672 内嵌 JPEG；压缩 RAW 2 与 HQ / ARW6 的传感器解码由 LibRaw 202611 快照提供）、**Canon CR2**、**iPhone ProRAW DNG** 以及 16-bit 线性 DNG。

**LibRaw 202611 快照实测机型**：Nikon **Z50 II、Z5 II、Z8** 的高效率 / 高效率★ NEF，以及 Sony Alpha 7 V 的压缩 RAW 2、HQ（ARW6）。无法解码时仍会回退内嵌 JPEG 并提示。其他品牌使用同一扩展名集合和分层管线，但尚未逐一验证——如果某个具体机型表现异常，请带上相机型号、扩展名和现象开 Issue。

### 标准图片

- **JPEG** `.jpg` `.jpeg` `.jpe` `.jfif` · **PNG** `.png` · **TIFF** `.tif` `.tiff` · **BMP** `.bmp` · **GIF** `.gif`（第一帧）· **WebP** `.webp`——由 Windows WIC 解码，支持 EXIF 面板。
- **HEIC / HEIF** `.heic` `.heif` `.hif` · **AVIF** `.avif`——由随包、自建（libheif 1.23.7 / libde265 1.1.3 / dav1d 1.6.0 官方源码）的 libheif 解码，不可用时回退 Windows 解码器，支持 EXIF 面板。

### RAW 的预览方式

1. **相机内嵌 JPEG**——直接读取容器里最大的一张 JPEG（TIFF IFD 的 `JpgFromRaw` / `PreviewImage` / JPEG Strip、Fujifilm RAF 头、Canon CR3 `PRVW` 盒），全尺寸、秒开。
2. **专门解码器**——16-bit 线性 RGB DNG（如 LUMEN RAW 导出）由内置读取器解码；Canon CR3 HDR-PQ 用随包的 libde265 解码 HEVC 预览并做 PQ → SDR 映射。
3. **LibRaw 202611 快照**——Sony Alpha 7 V 的压缩 RAW 2 / HQ（ARW6）与 Nikon 高效率 / 高效率★ NEF（实测 Z50 II、Z5 II、Z8）：半尺寸传感器解码并用相机色彩矩阵转换到 sRGB；无法解码时仍会回退内嵌 JPEG 并提示。
4. **LibRaw 0.21.1**——先取内嵌缩略图，没有可用预览时再做半尺寸传感器解码。
5. **Windows WIC**——最后兜底（例如系统已安装 Microsoft Raw Image Extension）。

方向规则：优先用内嵌 JPEG 自带的 EXIF Orientation，其次是 RAW 的 Orientation，与 lumen-raw 的规则一致。

### 设计工程文件（只读）

工程文件以只读方式打开，绝不修改原文件。各类文件直接读取自身已保存的内容：

| 格式 | 扩展名 | 预览方式 |
| --- | --- | --- |
| **Photoshop** | `.psd` `.psb` `.psdt` | 解码合并后的合成图像为 RGB（支持原始 / RLE / ZIP 压缩；RGB、灰度、CMYK、索引色、位图、双色调与 Lab 模式；8 / 16 / 32 位）。多通道文档回退到内嵌 JPEG 缩略图。文档面板：颜色模式、位深、通道数、图层数、分辨率（DPI）、ICC 配置文件、XMP 标题 / 作者 / 版权 / 软件 / 日期。 |
| **Illustrator** | `.ai`（以 PDF 兼容方式保存） | XMP 元数据，文件内含内嵌 JPEG 时显示最大的一张。矢量图形无法在此渲染：纯矢量文件只显示文档信息和提示。旧版 EPS 格式 `.ai` 不支持。 |
| **Lightroom 目录** | `.lrcat`（SQLite） | 无图片，只显示目录摘要：目录版本、照片数、文件夹数、收藏夹数、文件大小。 |
| **Krita** | `.kra` | 已渲染的 `mergedimage.png`（或 `preview.png`），以及尺寸、图层数和 Krita 版本。 |
| **Sketch** | `.sketch` | `previews/preview.png`，以及尺寸和 Sketch 版本。 |

### 不支持

- **Sigma X3F**、**GoPro GPR**、**ARRI RAW**。
- GIF / WebP / HEIC 序列动画：只显示第一帧。
- SVG、GIMP `.xcf`、Affinity `.afphoto`、Adobe InDesign `.indd`、Clip Studio Paint `.clip`、Procreate 以及 Lightroom 预览缓存（`.lrprev`）均不支持（其中部分已有专门的 QuickLook 插件）；旧版 EPS 格式 `.ai` 不支持，纯矢量 `.ai` 只显示元数据。

RAW 扩展名集合与管线参考 [lumen-raw](https://github.com/hety0211/lumen-raw)；本插件额外提供 HEIC / HEIF / AVIF 预览、QuickLook 原生 EXIF 面板以及缓存 / 预取（完整对照见[支持说明](docs/SUPPORT.zh-CN.md)）。

## 多语言与 QuickLook 覆盖范围

### 界面语言

| 软件 | 界面语言 |
| --- | --- |
| **QuickLook 4.6.0**（宿主） | 29 种语言：العربية、Català、Deutsch、Ελληνικά、English、Español、Français、עברית、हिन्दी、Magyar、Indonesia、Italiano、日本語、한국어、मराठी、Norsk bokmål、Nederlands、Polski、Português (Brasil)、Português (Portugal)、Română、Русский、Slovenčina、Svenska、Türkçe、Українська、Tiếng Việt、简体中文、繁體中文 |
| **本插件**（v4.1.0-beta.3） | **随包 `Translations.config`，覆盖 QuickLook 全部 29 种语言块**，通过 QuickLook.Common 的 `TranslationHelper` 读取插件自己的配置文件（显式路径；回退顺序与 QuickLook 一致：精确语言 → 父语言 → `en` → 键名）。**简体中文 / 繁體中文 / English** 为完整维护的源码翻译；其余 26 种语言已提供完整机器翻译（第一版，欢迎母语者修正）。语言检测沿用 Windows 显示语言，并在中文 Windows 宿主线程语言异常时回退 `InstalledUICulture` / `GetUserDefaultUILanguage()`。Core 不内嵌任何 UI 文本，只用 `LocKeys` 键 + 注入的 `UiLanguage.Get(key)`。文档：[English](README.md) / [简体中文](README.zh-CN.md)。 |

欢迎为插件补充翻译——所有界面文字都在 `src/QuickLook.Plugin.PhotoPro/Translations.config` 的对应语言块中（键名见 `src/PhotoPro.Core/LocKeys.cs`）；机器学习/人工译文都可以直接提交，`TranslationsConfigTests` 会检查 29 种语言块的键是否齐全、非空且确实已翻译。

### 地名的汉化范围与理由

本插件在中文界面下只对**国家**和**省/州一级行政区**做汉化；中国大陆与港澳台显示中文地名（港澳台按大陆官方命名），**其他国家的城市与区 / 街道名称保留原文英文**。

原因是地名的“字面翻译”和当地实际叫法经常不一致：例如新西兰的 **Auckland City** 大家直接叫 City，而不是翻译出来的「奥克兰大都会」；**Mission Bay** 当地居民、游客和中文互联网也都叫 Mission Bay，没有人叫「教会湾」。这些翻译本身也许没错，但不是当地人、游客和中文网络实际使用的名称，照搬只会让用户困惑。因此本插件不做这类缺少通行度的地名翻译：国家和一级行政区（如 `新西兰 / 奥克兰大区`）用中文，城市与街区保留英文原名（如 `Auckland`、`Mission Bay`）。


### QuickLook 支持什么 vs. 本插件增加了什么

| 方面 | QuickLook 4.6.0 自带 | 本插件 |
| --- | --- | --- |
| 非照片文件 | 文本/代码、Markdown、CSV、PDF、Office 文档、压缩包、字体、视频/音频、邮件、证书、PE/ELF，以及 60+ 社区插件… | 不接管（仍由 QuickLook 自带插件处理） |
| 照片与 RAW 预览 | 自带 Image Viewer（WIC / ImageMagick / Magick.NET，依赖其内置的 LibRaw/exiv2），以及 SVG、PSD、HDR、EXR、JPEG 2000、JXL、JXR、DICOM、APNG/动图 GIF/WebP… | 接管照片格式（优先级 31 > ImageViewer 0）：JPEG、PNG、TIFF、BMP、GIF、WebP、HEIC/HEIF、AVIF 与相机 RAW——采用「相机内嵌 JPEG 优先」策略，HEIC/AVIF 由内置 libheif 解码 |
| EXIF 信息 | 没有专门的 EXIF 面板（仅用于方向和缩略图） | 完整 EXIF 面板：关键参数卡片、分组明细、GPS、厂商注释、全部标签 |
| 新机型 RAW（Sony Alpha 7 V / ILCE-7M5） | 取决于 ImageViewer 内置 LibRaw 版本 | 直接读取 TIFF IFD 的 `JpgFromRaw`，显示 14-bit 位深与 Sony RAW 压缩类型，有损 *Compressed RAW 2* 也能全尺寸预览 |
| 16-bit 线性 RGB DNG | — | 内置 `LinearDngReader`（LUMEN RAW 导出等，支持 `ColorMatrix1` 宽色域转换） |
| 多语言 | 29 种界面语言 | 简体中文 + 繁體中文 + English（跟随 Windows 显示语言），详见上节地名汉化范围 |

## 安装

1. 打开 [Releases](https://github.com/Chenghao999/quicklook-photo-pro/releases)，下载 `QuickLook.Plugin.PhotoPro-4.1.0-beta.3.qlplugin`。
2. **双击**它（或在资源管理器中选中后按空格），QuickLook 会弹出插件安装面板，点击安装。
3. 右键系统托盘里的 QuickLook 图标 → **Quit**，然后重新启动 QuickLook。
4. 在资源管理器里选中照片按空格即可。

**手动安装**：把 `QuickLook.Plugin.PhotoPro-4.1.0-beta.3.zip` 解压到

```
%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.PhotoPro\
```

（便携版 QuickLook 则是程序目录下的 `UserData\QuickLook.Plugin\QuickLook.Plugin.PhotoPro\`），然后重启 QuickLook。

**卸载**：删除 `QuickLook.Plugin.PhotoPro` 文件夹，重启 QuickLook。

**从 3.x（`QuickLook.Plugin.PhotoExifPreview`）升级**：4.0 将程序集与命名空间改为 `QuickLook.Plugin.PhotoPro`。面板 / 直方图设置会在首次运行时自动迁移，旧环境变量 `PHOTOEXIF_*` 仍作为回退读取。安装后请删除旧的 `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.PhotoExifPreview\` 文件夹（便携版为 `UserData\QuickLook.Plugin\...`）并重启 QuickLook——新插件优先级更高（31 > 30）会立即接管，但删掉旧目录可避免同时加载两份插件。

**运行要求**

- Windows 10 / 11 **x64 / x86 / ARM64**（三种架构的原生库均随包提供；ARM64 Windows 上官方 x64 版 QuickLook 通过仿真加载 x64 原生库，原生 ARM64 宿主则选用 `arm64/`）
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.6.0（在 4.6.0 上开发和测试；更早的 4.x 未验证）
- .NET Framework 4.6.2 或更高（Windows 10/11 自带 4.8）
- 建议安装对应进程架构（x64 / x86 / ARM64）的 Microsoft Visual C++ 2015–2022 运行库（LibRaw / libheif 原生库需要；Sony ARW、CR2、NEF、DNG、RAF 的内嵌 JPEG 路径不依赖它）

## 使用说明

- 选中照片按 **空格**：左侧显示照片，右侧显示 EXIF 信息。
- 面板顶部：文件名、格式、大小；快门 / 光圈 / ISO / 焦距 / 曝光补偿参数卡片；相机与镜头。
- 中段分组：**拍摄参数**（曝光程序/模式、测光、闪光灯、白平衡、最大光圈、亮度值、对比度/饱和度/锐度等）、**器材**（机身与镜头序列号、镜头规格、Sony Lens ID 映射等）、**图像与文件**（有效像素尺寸、位深、RAW 压缩格式、色彩空间、ICC 配置文件、固件、EXIF 版本）、**时间**（含亚秒与时区）、**位置**（相机 GPS 坐标、海拔、拍摄方向 / 目标经纬度 / 目标方位 / 轨迹方向 / 速度等，以及离线解析出的国家 / 省州 / 城市 / 区或街区）、**作者与版权**、**IPTC**（标题、说明、关键词、作者、版权等）。
- 底部「**全部 EXIF 标签（N）**」：点击展开 MetadataExtractor 读到的所有目录与标签（含 Sony MakerNote、GPS、文件信息等）。
- 按 **`I`**（预览窗口需处于激活状态，例如点一下图片或面板）或点击右上角「隐藏信息」：收起右侧面板只看图。
- 按 **`Ctrl` + `0`–`5`** 或点击面板里的星星打分（`0` 为清除），结果保存到照片旁的 `.xmp` 附件，并在面板和照片左上角显示。
- 左下角徽标会写明预览来源，例如 `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2 · 520 ms`。

## 技术实现

RAW 预览与元数据方案参考了 [hety0211/lumen-raw](https://github.com/hety0211/lumen-raw)（**只读参考，未 fork、未复制代码**），并适配到 QuickLook 的 .NET Framework 4.6.2 插件环境：

- **QuickLook 插件模型**：实现 `QuickLook.Common.Plugin.IViewer`，`Priority = 20`（高于内置 ImageViewer 的 `0`，低于 PluginInstaller 的 `int.MaxValue`）。`PluginManager` 会从 `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\` 递归加载 `QuickLook.Plugin.*.dll`；`.qlplugin` 是根目录包含 `QuickLook.Plugin.Metadata.config`（`Namespace / Version / Description`）的 zip。界面为纯 C# 构建的 WPF 控件（无 XAML），因此可在 macOS/Linux 上用 .NET SDK 交叉编译 net462 插件。
- **星级评分**（`XmpRatingWriter`）：把 `xmp:Rating` 写入已有的 `.xmp` 附件（保留其他字段），没有附件时新建 `NAME.xmp`；绝不修改照片本身，并同步刷新内存 / 磁盘预览缓存。
- **格式路由**（`PhotoFormats`）：扩展名白名单 + 无扩展名文件按魔数识别（JPEG/PNG/TIFF/HEIF/AVIF/CR3/RAF/ORF/RW2/WebP）。
- **内嵌 JPEG 提取**（`EmbeddedPreviewExtractor`）：遍历 TIFF IFD 链（大小端、ORF/RW2 魔数），收集 `JPEGInterchangeFormat/Length (0x0201/0x0202)` 与 JPEG 压缩的 Strip `(0x0111/0x0117)`，用 JPEG SOF 读出尺寸后取像素数最大的一张；RAF 读第 84/88 字节的偏移与长度。lumen-raw 在 LibRaw 打不开文件（Sony *Compressed RAW 2*，ILCE-7M5）时用 ExifTool 取内嵌 JPEG；这里改为纯托管解析，零外部依赖，Alpha 7 V 提取预览约 4 ms。
- **16-bit 线性 DNG**（`LinearDngReader`）：读取未压缩的 16-bit RGB/LinearRaw DNG Strip（Predictor 1/2），有 `ColorMatrix1` 时先做原色转换，再用 64K 查找表做 sRGB 传递曲线，并缩放到长边 3840 px 用于预览——对应 lumen-raw 的 `dng.py` / `to_srgb_primaries`。
- **LibRaw**（`Sdcb.LibRaw` 0.21.1.7 + `Sdcb.LibRaw.runtime.win64`）：从插件目录 `libraw\` 预加载原生库（`libraw.dll` 由 `raw_r.dll` 改名以匹配 P/Invoke 名，另带 `jpeg8.dll`、`lcms2.dll`、`zlib1.dll`）；先尝试 `ExportThumbnail`，再尝试半尺寸 `DcrawProcess`。
- **LibRaw 202611 快照**（`Raw23Decoder`）：随包唯一的 LibRaw 运行库 `libraw23\raw23_bridge.dll`（已取代第三方 LibRaw 0.21 / Sdcb.LibRaw 包），由官方 LibRaw 202611 快照源码（固定 commit `a9a14b1970d1`，版本 `0.23.0-Snapshot202611`）与 `tools/raw23/raw23_bridge.cpp` 通过 GitHub Actions（`.github/workflows/raw23.yml`，Windows runner + MSVC x64/x86/ARM64）自行构建（单线程、不依赖 JPEG/LCMS/zlib，也不含任何第三方预编译二进制；构建方式见 `tools/raw23/README.md`）。以精简 C 接口（`raw23_open` / `raw23_pixels` / `raw23_close`）调用快照的传感器解码，覆盖 Sony ARW6（Alpha 7 V 压缩 RAW 2 / HQ）与 Nikon 高效率 / 高效率★ NEF（实测 Z50 II、Z5 II、Z8）。快照返回线性的、已做相机白平衡的 16-bit 相机 RGB 像素，插件按相机色彩矩阵（行归一化使白色保持白色，与 LibRaw `cam_xyz_coeff` / lumen-raw 相同）转换到线性 sRGB 并编码为 8-bit sRGB。无法解码时回退到内嵌 JPEG / 后续 LibRaw 层并给出提示。
- **HEIF/AVIF**（`HeifDecoder`）：约 10 个 libheif C API 的 P/Invoke，调用 `libheif\libheif.dll`（来自 `FileOnQ.Imaging.Heif` 1.0.1 的原生文件，配 `libde265.dll` 解码 HEVC、`dav1d.dll` 解码 AV1，合计约 2 MB），失败时回退 WIC。
- **Canon CR3 HEVC**（`Cr3HevcPreview`）：在前 4 MiB 中查找带 `hvcC` 负载的 `PRVW` / `THMB` 盒，把 `hvcC` 参数集与 `IMGD` 图像 NAL 单元拼成 NAL 列表，用 `libde265.dll`（随包已带；`de265_start_worker_threads` 最多 4 个工作线程，失败则单线程重试）解码，再将平面 Y'CbCr 直接转成 sRGB——BT.2020 PQ → SDR 采用 BT.2408 的 203 nit 参考白与高光滚降，公式与 lumen-raw 的 `previews.py` 相同。
- **多核调度与大图性能**：HEVC 工作线程（≤ 4）；`LinearDngReader` 把输出行分给多个核心、每个工作线程独立 FileStream 与 Strip 缓存；WPF 的 `BitmapImage` / `BitmapDecoder` / `TransformedBitmap` 解码放在插件的后台 `Task` 中完成并冻结后才交给 UI 线程赋值；超过 3840 px 长边的 WIC 原图直接按 3840 px 解码；`PreviewPipeline.Build` 接受 `CancellationToken`，快速切换文件时丢弃过期任务。
- **ICC 色彩管理**（`IccProfile` / `IccExtractor`）：在 Core 中解析 ICC v2/v4 矩阵/TRC RGB 配置文件（`curv` 曲线表/幂函数、`para` 参数曲线 0–4；sRGB 等效配置自动跳过），从 JPEG APP2 `ICC_PROFILE` 分段与 HEIC/HEIF/AVIF 的 `colr` 盒（`prof` / `rICC`）提取内嵌 ICC；没有内嵌 ICC 但 EXIF ColorSpace = Adobe RGB 或 Interoperability Index = R03 时使用程序生成的内置 Adobe RGB (1998) ICC v4。界面解码路径（原图 WIC、RAW 内嵌 JPEG）把源 ICC 字节交给 WPF `ColorConvertedBitmap` 转成 sRGB（失败时回退未转换位图）；libheif 像素路径由 Core 直接按色彩空间矩阵与传递曲线转换（查找表加速）。与 lumen-raw 一致转换到显示空间。
- **多语言**（`UiLanguage` / `TranslationLoader` / 插件 `UiText` + `Translations.config`）：Core 不内嵌 UI 文本，所有文案是 `LocKeys` 常量键 + 注入的 `UiLanguage` 上下文（`Get(key)` 查找）；插件把 `Translations.config` 放在插件 DLL 旁并由 `QuickLook.Common.Helpers.TranslationHelper.Get(id, file, locale, failsafe)` 读取，回退顺序与 QuickLook 相同（精确语言 → 父语言 → `en` → 键名）；CLI / 测试使用 `TranslationLoader` 读取同一份 XML。
- **EXIF**（`ExifReader`）：MetadataExtractor 2.8.1 读取 EXIF / GPS / Sony MakerNote / HEIF 元数据；常见枚举做了中文化；Sony `SonyRawFileType`（SubIFD tag `0x7000`）映射为 `Sony Lossless Compressed RAW 2` 等文本；位深取 SubIFD `BitsPerSample`。
- **离线逆地理编码**（`GeoGeocoder`）：数据集随 `PhotoPro.Core.dll` 以 `Geo/geo-data.bin.gz.part*`（1 MB 分片，加载器按顺序拼接）形式分发，由 `tools/geonames/build_geo_data.py` 从 GeoNames（cities500、admin1、countryInfo、alternateNamesV2、CN 全量数据，CC BY 4.0）和 Natural Earth 国界（公有领域）生成。25 km 内人口最多的居民点为**城市**，同一省/州内最近的本地地点为**区 / 街道**（如杭州的 Mishixiang、纽约的 Tribeca、东京的 Eifuku）。25 km 内没有任何居民点的偏远地区，会继续在 **150 km** 内找最近的有常住人口的居民点，给出省/州与近似城市，并把该省/州内最近的本地地点作为区 / 街道（如云南乡村照片 → `Yunnan / Jianshui / Guishan`）；再远则用 0.25° 国家栅格只给出国家。英文界面显示英文地名；中文界面下所有国家的国家与省/州一级名称显示中文（来自 GeoNames alternateNamesV2 与国家/省官方名称，OpenCC 繁体转换），中国大陆与港澳台进一步显示中文城市 / 区街道（中国大陆使用 GeoNames CN 全量数据 ADM2/ADM3/ADM4 官方全称，含市 / 区 / 县 / 街道及民族自治名称，如 `中国 / 浙江省 / 杭州市 / 米市巷街道`、`中国 / 河南省 / 洛阳市 / 洛龙区`、`瀍河回族区`；港澳台使用 cities500 内嵌中文别名与官方省名表，如 `中国 / 香港特别行政区 / 香港 / 旺角`、`中国 / 澳门特别行政区 / 澳门 / 大堂区`、`中国 / 台湾省 / 台北 / 内湖`，繁体对应 `香港特別行政區`、`澳門特別行政區`、`台灣省`）；其他国家城市与区街道**有意保留英文原名**（原因见「地名的汉化范围与理由」）。不联网，数据集只在第一次遇到 GPS 照片时解压加载。`tools/geonames/build_immich_geodata.py` 还可从同一批原始数据生成中文 Immich `/build/geodata` 数据包：中国大陆用官方行政区划全称，港澳台归入中国并采用大陆官方命名，其他国家只汉化国家与 admin1 省/州名、城市与区街道保留英文；同时生成供旧版 Immich 使用的 `i18n-iso-countries` 兼容包。
- **体积**：安装包约 8.8 MB（LibRaw 0.21 与 libheif 原生库各约 2 MB，LibRaw 202611 快照桥接库约 1.2 MB，加约 4.7 MB 的离线地名数据集）；不需要 Magick.NET（QuickLook 自带 ImageViewer 用的那个约 100 MB）。

## 项目结构

```
quicklook-photo-pro/
├── src/
│   ├── PhotoPro.Core/              # 跨平台核心库（netstandard2.0 + net8.0）
│   │   ├── PhotoFormats.cs                 # 扩展名 / 魔数路由
│   │   ├── JpegProbe.cs                    # JPEG SOF 尺寸与 APP1 Orientation
│   │   ├── EmbeddedPreviewExtractor.cs     # TIFF IFD / RAF 内嵌 JPEG 提取
│   │   ├── LinearDngReader.cs              # 16-bit 线性 RGB DNG 读取器（按行并行解码）
│   │   ├── Cr3HevcPreview.cs               # CR3 HEVC 盒解析 + libde265 + PQ→SDR
│   │   ├── LibRawDecoder.cs                # Sdcb.LibRaw 封装 + 原生库预加载
│   │   ├── HeifDecoder.cs                  # libheif P/Invoke
│   │   ├── ExifReader.cs / PhotoMetadata.cs
│   │   ├── GeoGeocoder.cs                  # 离线逆地理编码（内嵌 GeoNames 数据集）
│   │   ├── Geo/geo-data.bin.gz.part00..04  # 由 tools/geonames/build_geo_data.py 生成的数据集分片
│   │   └── PreviewPipeline.cs              # 分层预览决策与方向合并规则
│   ├── QuickLook.Plugin.PhotoPro/  # net462 WPF 插件（无 XAML）
│   │   ├── Plugin.cs                       # IViewer 实现
│   │   ├── PreviewSizing.cs                # 窗口自适应尺寸
│   │   └── PhotoPreviewPanel.cs            # 图片区 + EXIF 面板
│   └── PhotoPro.Cli/               # 控制台验证工具（photopro）
├── tools/geonames/build_geo_data.py       # 重新生成内嵌逆地理编码数据集
├── tools/geonames/build_immich_geodata.py # 生成中文 Immich /build/geodata 数据包
├── tools/release.py                       # 一键发布（改版本、测试、打包、CI、校验和、发布）
├── tests/PhotoPro.Tests/           # xUnit 测试（317 项）
│   └── fixtures/                           # 合成的小 JPEG（无个人数据）
├── packaging/
│   ├── QuickLook.Plugin.Metadata.config    # .qlplugin 元数据
│   └── pack.sh                             # 构建并生成 .qlplugin / .zip
├── .github/workflows/build.yml             # CI：测试 + 打包
├── docs/
│   ├── SUPPORT.md / SUPPORT.zh-CN.md       # 支持说明（EN / 中文）
│   ├── TESTING.md / TESTING.zh-CN.md       # 测试计划（EN / 中文）
│   └── ROADMAP.md / ROADMAP.zh-CN.md       # 后续修改计划（EN / 中文）
├── README.md                               # 英文主文档
├── THIRD-PARTY-NOTICES.md
├── CONTRIBUTING.md / CONTRIBUTING.zh-CN.md # 参与贡献指南与修改条件（EN / 中文）
└── README.zh-CN.md
```

## 从源码构建与测试

只需要 .NET 8 SDK（macOS / Linux / Windows 均可）：

```bash
# 1. 单元测试（合成样例）
dotnet test tests/PhotoPro.Tests/PhotoPro.Tests.csproj

# 2. 用你自己的 Sony ARW 做端到端冒烟测试（文件不会被提交）
PHOTOPRO_TEST_ARW="/path/to/A7V06409.ARW" \
  dotnet test tests/PhotoPro.Tests/PhotoPro.Tests.csproj

# 3. 命令行验证任意照片：打印 EXIF、写出预览图与报告
dotnet run --project src/PhotoPro.Cli -- /path/to/photo.ARW --out-dir out --all-tags
#    加 --lang en 可输出英文报告与 EXIF 标签

# 4. 打包 .qlplugin（输出到 artifacts/）
./packaging/pack.sh

# 5. 一键发布（发布说明里需包含 PENDING_SHA256 占位符）
python3 tools/release.py 1.15.0 --notes-file /tmp/release-v1.15.0-notes.md
```

在 Windows 上运行 CLI 验证 LibRaw / libheif 路径时，可以把解压后的包目录中的原生库路径传给环境变量：
`PHOTOPRO_LIBRAW_DIR=...\libraw`、`PHOTOPRO_LIBHEIF_DIR=...\libheif`。

### 本地验证记录（macOS 交叉构建）

- `dotnet test`：**317 / 317 通过**（含 `Translations.config` 29 种语言块 / 全部键非空且已翻译 / 回退与注入本地化测试；IPTC / GPS 方向与目标字段 / Sony Lens ID 映射测试；HDR HEIC（gain map 元数据 / PQ·HLG → SDR）测试；LibRaw 202611 相机矩阵 → sRGB 转换与扩展名候选判断；ICC 色彩管理：矩阵/TRC 解析、Display P3 / Adobe RGB → sRGB 转换、JPEG APP2 分段与 HEIF colr 提取、EXIF Adobe RGB 回退与内嵌 ICC 优先；合成 ARW/CR2/NEF/RAF TIFF 结构、内嵌 JPEG 提取、EXIF 解析、方向规则、16-bit 线性 DNG 解码的 Strip / Predictor / 缩放 / ColorMatrix1 与并行行解码、CR3 HEVC 盒解析、HEVC Y'CbCr → sRGB 与 PQ → SDR 色彩转换（参考值取自 lumen-raw 的数学）、任务取消、libheif 不可用回退）。
- 真实样片 CLI 验证：
  - Sony Alpha 7 V `A7V06409.ARW`（41 MB，14-bit，Sony Lossless Compressed RAW 2）→ `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸`；EXIF：`1/250 s · f/4 · ISO 100 · 200 mm · 0 EV · Sony ILCE-7M5 · FE 70-200mm F4 Macro G OSS II · 2026-11-29 16:48:57.865 (UTC+08:00)`；
  - Canon CR2 `IMG_0170.CR2` → `TIFF JPEG Strip · 5184 × 3456 · 全尺寸 · 应用方向 6`；
  - iPhone ProRAW DNG → `TIFF JPEG Strip · 4032 × 3024 · 全尺寸 · 应用方向 6`；
  - 机内 JPEG 与 HEIC（EXIF 读取）。
- **未在 macOS 上运行的部分**：WPF 插件界面与 Windows 原生库（LibRaw / libheif）需要在 Windows 上实测，见下方清单。

## Windows 实测清单

1. 双击 `QuickLook.Plugin.PhotoPro-4.1.0-beta.3.qlplugin` → QuickLook 弹出安装面板 → 安装 → 退出并重启 QuickLook。
2. 选中一张 Alpha 7 V 的 **ARW** 按空格：
   - 画面方向正确、满幅 3:2，无黑边、无裁切错位；
   - 左下角徽标显示 `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2`；
   - 右侧面板出现快门 / 光圈 / ISO / 焦距 / 曝光补偿卡片，相机 `Sony ILCE-7M5`、镜头、拍摄时间；点击「全部 EXIF 标签」可展开完整列表。
3. 竖拍 ARW（如果相机方向传感器生效）：照片应竖直显示，不被二次旋转。
4. 机内设为「压缩 RAW」（有损，ARW 6.0）的 ARW：同样应显示全尺寸内嵌 JPEG 预览。
5. 按 `I` 键 / 点击右上角按钮切换信息面板；按 `H` 键 / 点击右上角「直方图 (H)」在右侧面板机型、镜头下方显示 / 隐藏直方图（默认关闭，状态会记住；直方图右上角按钮可在「RGB 三色」与「纯白」之间切换）；按 `R` / `Shift+R` / 点击「旋转 (R)」旋转预览（显示旋转角度徽标，`Ctrl+R` 重置）；拖动窗口大小，图片应保持比例。
6. 预览 JPEG / HEIC / PNG / TIFF：图像正常、EXIF 面板正常；HEIC 即使没装商店扩展也应能显示（由内置 libheif 解码）。
7. 异常时请查看 QuickLook 日志 `%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log`，或把界面上的错误文字截图反馈。

## 已知限制

- 原生库（LibRaw / libheif / libde265）随包提供 **Windows x64、x86 与 ARM64** 版本；若宿主架构没有对应二进制则回退到内嵌 JPEG / WIC，此时 CR3 等依赖 LibRaw 的格式可能无法预览。
- Canon CR3 的 HDR-PQ HEVC 预览解码已实现（libde265 + PQ → SDR），但目前只用合成码流做过单元测试，仍需一张真实 HDR-PQ CR3 样片（如 EOS R5 Mark II）验证。
- WebP 依赖 Windows 自带的 WIC 解码器（Windows 11 通常已内置 WebP 图像扩展）。
- 动画 GIF 只显示第一帧。
- 仅用于预览显示：预览解码上限为 3840 px 长边（不影响 EXIF 读取，不做导出）。
- 界面语言：简体中文 / 繁體中文 / English（跟随 Windows 显示语言自动选择；宿主线程语言不是中文时回退到 `InstalledUICulture` / `GetUserDefaultUILanguage()`）。
- Sigma X3F、GoPro GPR、ARRI RAW 暂不支持。

## 致谢与许可

- [lumen-raw](https://github.com/hety0211/lumen-raw) — RAW 预览分层策略、内嵌 JPEG 回退、方向合并规则与线性 DNG 做法的参考来源。
- [QL-Win/QuickLook](https://github.com/QL-Win/QuickLook) — 宿主程序与插件接口。
- [LibRaw](https://www.libraw.org/) / [Sdcb.LibRaw](https://github.com/sdcb/Sdcb.LibRaw)、[MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet)、[libheif](https://github.com/strukturag/libheif) / libde265 / dav1d。

本项目代码以 [GNU General Public License v3.0（GPL-3.0）](LICENSE) 发布；随包分发的第三方组件及其许可详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)；地名数据来自 GeoNames（CC BY 4.0）与 Natural Earth（公有领域）。
