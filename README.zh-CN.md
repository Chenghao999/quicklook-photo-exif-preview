# QuickLook Photo EXIF Preview

[English](README.md) | **简体中文**

一款给 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 用的照片预览插件：**按空格就能看照片（包括各品牌 RAW），并在右侧面板完整展示 EXIF 拍摄信息。** 优先适配 Sony A7M5（ILCE-7M5 / ARW）。

[![Release](https://img.shields.io/github/v/release/Chenghao999/quicklook-photo-exif-preview)](https://github.com/Chenghao999/quicklook-photo-exif-preview/releases)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

## 文档

- [支持说明](docs/SUPPORT.zh-CN.md) — 完整支持矩阵、RAW 预览管线、EXIF 字段、平台要求与限制
- [测试计划](docs/TESTING.zh-CN.md) — 已验证内容、Windows 测试矩阵、多语言检查与发布回归清单
- [后续修改计划](docs/ROADMAP.zh-CN.md) — 接下来要改什么，包括与 QuickLook 自身 `Translations.config` 多语言机制的对齐

---

## 作者的话

我是一个摄影爱好者。主力机是 **Sony A7M5**，之前也用过 **Sony α7 II（A7M2）**、**Canon EOS R6 Mark III** 和 **Canon EOS 7D**。

Windows 和 QuickLook 本身并不支持相机 RAW 的预览；平时选片时想看一眼快门、光圈、ISO、镜头这些拍摄信息也很麻烦——要么打开修图软件，要么去翻资源管理器属性。QuickLook 自带的 Image Viewer 也只是把图画出来，看不到拍摄参数，对 A7M5 这种新机身的 ARW 支持也不够理想：缩略图偏小、画面尺寸不对，或者干脆打不开。很多 RAW 格式它并不支持，这也是我做这个插件的原因。

所以我做了这个插件：**按空格就能预览照片和各种相机 RAW，右侧面板同时展示关键拍摄参数和完整 EXIF 信息**，不用离开资源管理器，也不用为了查一个参数再去开修图软件。因为我自己用 A7M5，所以 Sony ARW 是第一优先级；其余品牌沿用同一套管线支持（见[支持的格式](#支持的格式)）。

**欢迎大家一起来完善这个插件！** 欢迎提供更多图片样本（其他机型、其他品牌的 RAW / HEIC / JPEG 都可以），协助扩展更多格式、提升软件的实用性，提出更好的建议，或者直接参与进来，一起把它做得更好——欢迎更多摄影爱好者加入！

## 功能特性

- **按空格预览 + EXIF 面板**：支持 JPEG、PNG、TIFF、BMP、GIF、WebP、HEIC、HEIF、AVIF，以及 Sony、Canon、Nikon、Fujifilm、Panasonic、Olympus/OM System、Pentax、Samsung、Leica、Hasselblad、Phase One/Leaf/Mamiya、Epson、Minolta、Kodak 的 RAW 和 DNG。
- **Sony A7M5（ILCE-7M5）优先**：
  - A7M5 的 ARW 是 **14-bit**，并使用 *Lossless Compressed RAW 2*、*Compressed RAW 2*（ARW 6.0）等旧版 LibRaw 不认识的新压缩格式；
  - 插件直接解析 ARW 的 TIFF IFD 链，用相机写入的**全尺寸内嵌 JPEG（`JpgFromRaw`，7008 × 4672）**作为预览——秒开，不用等传感器解码，不会出现 7168×5120 的块网格黑边，对 LibRaw 完全打不开的有损 *Compressed RAW 2* 同样有效；
  - 面板显示位深（14 bit）与 Sony 的 RAW 压缩类型（如 `Sony Lossless Compressed RAW 2`）。
- **拍摄参数一屏可见**：顶部「参数卡片」固定为 2 × 2：第一行 等效焦距（35mm 等效）+ 光圈，第二行 快门 + ISO，下面按分组列出：拍摄参数、器材、图像与文件、时间、位置（有 GPS 时）、作者与版权，以及可展开的「全部 EXIF 标签」。
- **读取 XMP 星级评分**：从照片旁的 `.xmp` 附件（Lightroom 风格）或文件内嵌 XMP（JPEG / DNG / CR3 / ARW）读取 `xmp:Rating`（0–5），在 EXIF 面板里以 ★★★☆☆ 显示。
- **自动纠正方向**：完整支持 EXIF Orientation 1–8（含旋转与镜像），按 lumen-raw 的同款规则合并「内嵌 JPEG 自带方向」与「RAW 自身方向」。
- **HEIF/HEIC/AVIF 不依赖商店扩展**：内置 libheif（libde265 + dav1d）；不可用时回退 Windows WIC。
- **16-bit 线性 RGB DNG**：LUMEN RAW 导出的线性 DNG 等文件由内置读取器解码（线性 → sRGB 传递曲线、`ColorMatrix1` 宽色域 → sRGB），数学与 lumen-raw 的 `dng.py` 一致。
- **简体中文 / 繁體中文 / English 三语界面**：插件跟随 Windows 显示语言——`zh-CN` / `zh-SG` / `zh-Hans*` 显示简体中文，`zh-TW` / `zh-HK` / `zh-MO` / `zh-Hant*` 显示繁體中文，其他语言显示 English（EXIF 面板标签、枚举值、提示信息均已三语化）。
- **CR3 HEVC（HDR PQ）预览**：以 HDR PQ 拍摄的 Canon CR3（如 EOS R5 Mark II）内嵌的是 HEVC 码流而不是 JPEG。插件解析 `PRVW` / `THMB` 盒中的 HEVC 负载，用随包的 `libde265` 解码，并按与 lumen-raw 相同的数学做 BT.2020 PQ → SDR 色调映射。
- **缓存与预取**：最近看过的照片留在进程级 LRU 缓存中（EXIF 元数据 + 内嵌 JPEG 字节，实际上不设上限，2 GB 安全上限），另有持久化磁盘缓存（20 GB 安全上限，位于 `%LocalAppData%\pooi.moe\QuickLook\PhotoExifPreviewCache`）和最近若干张解码位图（4 GB 安全上限）；同文件夹的**后 2 张、前 2 张**（按资源管理器名称自然排序）会在后台预取，来回翻看或方向键连续浏览几乎瞬时。
- **多核调度与大图性能**：HEVC 预览使用 libde265 工作线程（最多 4 个）解码；16-bit 线性 DNG 按行分区多核并行解码；WPF 位图解码放在后台线程，只把冻结后的位图交给界面；超大原图直接按 3840 px 预览尺寸解码；快速翻页切换文件时会取消过期任务，不与新预览争抢 CPU。
- **顺手的小交互**：按 `I`（或点击右上角按钮）隐藏/显示 EXIF 面板，状态会被记住；按 `1` 切换 100% 显示，按住 Ctrl + 滚轮（或 Ctrl + `+` / `-`）放大缩小，放大后拖动或滚轮平移（右下角显示缩放百分比）；点击 `置顶` 可让窗口始终显示在最前（重启后保持）；面板可滚动；窗口按照片比例自适应；左下角徽标显示预览来源与耗时。

## 支持的格式

### RAW 的分层预览策略

所有 RAW 走同一套分层管线（参考 [lumen-raw](https://github.com/hety0211/lumen-raw)）：

| 层级 | 做法 | 典型文件 |
| --- | --- | --- |
| 1 | 直接解析容器取**最大内嵌 JPEG**：TIFF IFD 链的 `0x0201/0x0202`（JpgFromRaw / PreviewImage）与 `0x0111/0x0117` JPEG Strip（Compression 6/7）；Fujifilm RAF 头（第 84 字节 JPEG 偏移、第 88 字节长度） | Sony ARW、Canon CR2、Nikon NEF/NRW、Pentax PEF、Samsung SRW、Leica RWL、Hasselblad 3FR/FFF、Epson ERF、Kodak DCR/KDC、DNG、Fujifilm RAF |
| 1b | 内置 **16-bit 线性 RGB DNG** 读取器（未压缩、3 × 16-bit 采样、Photometric LinearRaw 34892 或 RGB 2） | LUMEN RAW 导出、其他线性 DNG 导出 |
| 1c | `.cr3` 的 **CR3 HEVC 预览**：解析 `PRVW` / `THMB` 盒（`hvcC` + `IMGD` + `colr`），拼接 NAL 单元，用随包的 **libde265**（工作线程）解码，并按 lumen-raw `previews.py` 做 BT.2020 **HDR PQ → SDR** 色调映射 | Canon CR3 HDR-PQ 文件（如 EOS R5 Mark II HDR 模式） |
| 2 | **LibRaw 0.21.1**（`Sdcb.LibRaw`）内嵌缩略图（`ExportThumbnail`） | Canon CR3（JPEG 预览）、CRW、Olympus ORF、Panasonic RW2、Minolta MRW、Phase One IIQ、Leaf MOS、Mamiya MEF，以及没有标准 TIFF 预览的 RAW |
| 3 | **LibRaw** 半尺寸传感器解码（相机白平衡、8-bit sRGB） | 没有可用内嵌预览的 RAW |
| 4 | Windows **WIC** 直接解码原始文件（例如已安装 Microsoft Raw Image Extension，或 TIFF 可读的 RAW 容器） | 最后兜底 |

方向规则等价于 lumen-raw 的 `thumb_flip` / `already_upright`：优先用内嵌 JPEG 自带的 EXIF Orientation；没有时用 RAW 的 Orientation，但若预览形状已经和竖直后的照片一致则不重复旋转（有些相机把预览存成竖直，却仍把 RAW 标记为旋转）。

### 按品牌的相机 RAW 格式

| 品牌 | 扩展名 | 预览来源 | 验证情况 / 说明 |
| --- | --- | --- | --- |
| **Sony** | `.arw` `.sr2` `.srf` | 内嵌 JPEG（JpgFromRaw / PreviewImage）→ LibRaw → WIC | ✅ **A7M5 / ILCE-7M5 真实样片验证**：14-bit、`Sony Lossless Compressed RAW 2`、JpgFromRaw 7008 × 4672。有损 `Compressed RAW 2`（ARW 6.0）走同一条全尺寸内嵌 JPEG 路径（不依赖 LibRaw）。其他 Sony 机身同一路径。 |
| **Canon** | `.cr2` `.cr3` `.crw` | CR2：IFD0 JPEG Strip → LibRaw。CR3：有 HEVC 预览时走 libde265；否则 LibRaw 缩略图 → 半尺寸传感器解码。CRW：LibRaw | ✅ CR2 用真实 EOS 7D 样片验证（5184 × 3456、方向 6）。✅ CR3 HEVC HDR-PQ 预览解码已实现（盒解析 + libde265 + PQ→SDR 均有单元测试）；仍需一张真实 R5 Mark II HDR CR3 样片验证。 |
| **Nikon** | `.nef` `.nrw` | 内嵌 JPEG → LibRaw → WIC | 高效率 / 高效率★ NEF（Z 8、Z 9、Z 50 II、Z 5 II）即使 LibRaw 无法解码传感器数据，也能打开全尺寸内嵌 JPEG（与 lumen-raw 相同回退）。 |
| **Fujifilm** | `.raf` | RAF 头部内嵌 JPEG → LibRaw | X-Trans 机型同样走内嵌 JPEG 路径。 |
| **Panasonic** | `.rw2` `.raw` | LibRaw 缩略图 → 半尺寸传感器解码 → WIC | 预览图存放在 Panasonic 厂商注释中，由 LibRaw 处理。 |
| **Olympus / OM System** | `.orf` | LibRaw 缩略图 → 半尺寸传感器解码 → WIC | 扩展名路由与 TIFF 读取器识别 ORF 魔数（`IIRO`/`IIRS`/`MMOR`）。 |
| **Pentax** | `.pef` | 内嵌 JPEG → LibRaw → WIC | |
| **Samsung** | `.srw` | 内嵌 JPEG → LibRaw → WIC | |
| **Leica** | `.rwl` `.dng` | 内嵌 JPEG / 线性 DNG 读取器 / LibRaw | RWL 基于 DNG，走 DNG 路径。 |
| **Hasselblad** | `.3fr` `.fff` | 有内嵌 JPEG 时优先 → LibRaw → WIC | |
| **Phase One / Leaf / Mamiya** | `.iiq` `.mos` `.mef` | 有内嵌 JPEG 时优先 → LibRaw → WIC | |
| **Epson** | `.erf` | 内嵌 JPEG → LibRaw → WIC | |
| **Minolta** | `.mrw` | LibRaw 缩略图 → 半尺寸传感器解码 → WIC | |
| **Kodak** | `.dcr` `.kdc` | 内嵌 JPEG → LibRaw → WIC | |
| **DNG**（Adobe、Apple、手机厂商、LUMEN RAW…） | `.dng` | 内嵌 JPEG → 16-bit 线性 RGB DNG 读取器 → LibRaw → WIC | ✅ 真实 iPhone DNG 验证（4032 × 3024、方向 6）。✅ 16-bit 线性 DNG（LUMEN RAW 导出结构，含 `ColorMatrix1` 宽色域转换）由单元测试覆盖。 |

> 只有 Sony ARW（A7M5）、Canon CR2 和 DNG 用真实相机文件验证过。其他品牌与 lumen-raw 使用同一扩展名集合，
> 依赖通用的 TIFF 预览 / LibRaw 路径；如果某个具体机型表现异常，请带上相机型号、扩展名和现象开 Issue。

### 标准图片格式

| 格式 | 扩展名 | 解码器 | EXIF 面板 |
| --- | --- | --- | --- |
| JPEG | `.jpg` `.jpeg` `.jpe` `.jfif` | Windows WIC（原始文件） | ✅ |
| PNG | `.png` | Windows WIC | ✅ |
| TIFF（含 16-bit） | `.tif` `.tiff` | Windows WIC | ✅ |
| BMP | `.bmp` | Windows WIC | ✅ |
| GIF（第一帧） | `.gif` | Windows WIC | ✅ |
| WebP | `.webp` | Windows WIC（Windows 11 自带 WebP 图像扩展） | ✅ |
| HEIC / HEIF | `.heic` `.heif` `.hif` | 内置 libheif（libde265）→ Windows WIC | ✅（用真实 HEIC 的 EXIF 验证） |
| AVIF | `.avif` | 内置 libheif + dav1d → Windows WIC | ✅ |

### 不支持

- **Sigma X3F**、**GoPro GPR**、**ARRI RAW**——与 lumen-raw 列出的三个不支持格式相同。
- GIF / WebP / HEIC 序列动画：只显示第一帧（本插件聚焦静态照片）。
- 非照片类栅格格式（SVG、PSD 等）仍交给 QuickLook 自带的 Image Viewer。

### 与 lumen-raw 的对照

| 方面 | lumen-raw | 本插件 |
| --- | --- | --- |
| RAW 扩展名集合 | ARW SR2 SRF、CRW CR2 CR3、NEF NRW、RAF、RW2、ORF、PEF、SRW、RWL、3FR FFF、IIQ MOS MEF、ERF MRW、DCR KDC、DNG | **同一集合**（另含 `.raw`），路由方式相同 |
| Sony A7 V 尺寸 / 有损 Compressed RAW 2 | 修正 DefaultCropSize + 回退全尺寸内嵌 JPEG | 直接读 TIFF IFD 链取全尺寸 `JpgFromRaw` 内嵌 JPEG（不依赖 LibRaw） |
| Nikon 高效率 NEF | 全尺寸内嵌 JPEG | 内嵌 JPEG 层（所有 RAW 的第一选择） |
| 16-bit 线性 DNG（LUMEN 导出） | `dng.py`（tifffile），线性 → sRGB，ColorMatrix1 原色转换 | `LinearDngReader`（纯 C#），同样的数学 |
| Canon CR3 HDR-PQ HEVC 预览 | 用 FFmpeg（OpenCV）解码并做 PQ → SDR | 用随包的 libde265（工作线程）解码，PQ → SDR 数学相同；无需 FFmpeg。待真实 HDR-PQ CR3 样片验证 |
| 标准图片 | JPEG / PNG / TIFF | JPEG / PNG / TIFF / BMP / GIF / WebP / **HEIC / HEIF / AVIF** |
| 定位 | 完整的 RAW 编辑器 | QuickLook 快速预览 + EXIF 查看器（只读、快） |

## 多语言与 QuickLook 覆盖范围

### 界面语言

| 软件 | 界面语言 |
| --- | --- |
| **QuickLook 4.6.0**（宿主） | 29 种语言：العربية、Català、Deutsch、Ελληνικά、English、Español、Français、עברית、हिन्दी、Magyar、Indonesia、Italiano、日本語、한국어、मराठी、Norsk bokmål、Nederlands、Polski、Português (Brasil)、Português (Portugal)、Română、Русский、Slovenčina、Svenska、Türkçe、Українська、Tiếng Việt、简体中文、繁體中文 |
| **本插件**（v1.2.13） | **简体中文**、**繁體中文** 与 **English**——根据 Windows 显示语言自动选择（`zh-CN` / `zh-SG` / `zh-Hans*` → 简体中文，`zh-TW` / `zh-HK` / `zh-MO` / `zh-Hant*` → 繁體中文，其余语言 → English）；若宿主线程的界面语言在中文 Windows 上不是中文，还会回退检查 `InstalledUICulture` 与 Win32 `GetUserDefaultUILanguage()`。覆盖查看面板、参数卡片、EXIF 分组标题、枚举值（曝光程序、测光、闪光灯、白平衡…）、预览来源说明与错误提示。文档：[English](README.md) / [简体中文](README.zh-CN.md)。 |

欢迎为插件补充更多界面语言——需要翻译的字符串是 `ExifReader.cs`、`PreviewPipeline.cs`、`PhotoPreviewPanel.cs` 与两个解码器里的一小组 `Pick(zh, en)` 文本，添加一种语言就是一个很小的 Pull Request。

### QuickLook 支持什么 vs. 本插件增加了什么

| 方面 | QuickLook 4.6.0 自带 | 本插件 |
| --- | --- | --- |
| 非照片文件 | 文本/代码、Markdown、CSV、PDF、Office 文档、压缩包、字体、视频/音频、邮件、证书、PE/ELF，以及 60+ 社区插件… | 不接管（仍由 QuickLook 自带插件处理） |
| 照片与 RAW 预览 | 自带 Image Viewer（WIC / ImageMagick / Magick.NET，依赖其内置的 LibRaw/exiv2），以及 SVG、PSD、HDR、EXR、JPEG 2000、JXL、JXR、DICOM、APNG/动图 GIF/WebP… | 接管照片格式（优先级 20 > ImageViewer 0）：JPEG、PNG、TIFF、BMP、GIF、WebP、HEIC/HEIF、AVIF 与相机 RAW——采用「相机内嵌 JPEG 优先」策略，HEIC/AVIF 由内置 libheif 解码 |
| EXIF 信息 | 没有专门的 EXIF 面板（仅用于方向和缩略图） | 完整 EXIF 面板：关键参数卡片、分组明细、GPS、厂商注释、全部标签 |
| 新机型 RAW（Sony A7 V / A7M5） | 取决于 ImageViewer 内置 LibRaw 版本 | 直接读取 TIFF IFD 的 `JpgFromRaw`，显示 14-bit 位深与 Sony RAW 压缩类型，有损 *Compressed RAW 2* 也能全尺寸预览 |
| 16-bit 线性 RGB DNG | — | 内置 `LinearDngReader`（LUMEN RAW 导出等，支持 `ColorMatrix1` 宽色域转换） |
| 多语言 | 29 种界面语言 | 简体中文 + 繁體中文 + English（跟随 Windows 显示语言） |

## 安装

1. 打开 [Releases](https://github.com/Chenghao999/quicklook-photo-exif-preview/releases)，下载 `QuickLook.Plugin.PhotoExifPreview-1.2.13.qlplugin`。
2. **双击**它（或在资源管理器中选中后按空格），QuickLook 会弹出插件安装面板，点击安装。
3. 右键系统托盘里的 QuickLook 图标 → **Quit**，然后重新启动 QuickLook。
4. 在资源管理器里选中照片按空格即可。

**手动安装**：把 `QuickLook.Plugin.PhotoExifPreview-1.2.13.zip` 解压到

```
%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.PhotoExifPreview\
```

（便携版 QuickLook 则是程序目录下的 `UserData\QuickLook.Plugin\QuickLook.Plugin.PhotoExifPreview\`），然后重启 QuickLook。

**卸载**：删除 `QuickLook.Plugin.PhotoExifPreview` 文件夹，重启 QuickLook。

**运行要求**

- Windows 10 / 11 **x64**（Windows ARM64 可用，但 x64 原生库无法加载，插件会回退到内嵌 JPEG / WIC）
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.6.0（在 4.6.0 上开发和测试；更早的 4.x 未验证）
- .NET Framework 4.6.2 或更高（Windows 10/11 自带 4.8）
- 建议安装 Microsoft Visual C++ 2015–2022 x64 运行库（LibRaw / libheif 原生库需要；Sony ARW、CR2、NEF、DNG、RAF 的内嵌 JPEG 路径不依赖它）

## 使用说明

- 选中照片按 **空格**：左侧显示照片，右侧显示 EXIF 信息。
- 面板顶部：文件名、格式、大小；快门 / 光圈 / ISO / 焦距 / 曝光补偿参数卡片；相机与镜头。
- 中段分组：**拍摄参数**（曝光程序/模式、测光、闪光灯、白平衡、最大光圈、亮度值、对比度/饱和度/锐度等）、**器材**（机身与镜头序列号、镜头规格等）、**图像与文件**（有效像素尺寸、位深、RAW 压缩格式、色彩空间、固件、EXIF 版本）、**时间**（含亚秒与时区）、**位置**（相机 GPS）、**作者与版权**。
- 底部「**全部 EXIF 标签（N）**」：点击展开 MetadataExtractor 读到的所有目录与标签（含 Sony MakerNote、GPS、文件信息等）。
- 按 **`I`**（预览窗口需处于激活状态，例如点一下图片或面板）或点击右上角「隐藏信息」：收起右侧面板只看图。
- 左下角徽标会写明预览来源，例如 `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2 · 520 ms`。

## 技术实现

RAW 预览与元数据方案参考了 [hety0211/lumen-raw](https://github.com/hety0211/lumen-raw)（**只读参考，未 fork、未复制代码**），并适配到 QuickLook 的 .NET Framework 4.6.2 插件环境：

- **QuickLook 插件模型**：实现 `QuickLook.Common.Plugin.IViewer`，`Priority = 20`（高于内置 ImageViewer 的 `0`，低于 PluginInstaller 的 `int.MaxValue`）。`PluginManager` 会从 `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\` 递归加载 `QuickLook.Plugin.*.dll`；`.qlplugin` 是根目录包含 `QuickLook.Plugin.Metadata.config`（`Namespace / Version / Description`）的 zip。界面为纯 C# 构建的 WPF 控件（无 XAML），因此可在 macOS/Linux 上用 .NET SDK 交叉编译 net462 插件。
- **格式路由**（`PhotoFormats`）：扩展名白名单 + 无扩展名文件按魔数识别（JPEG/PNG/TIFF/HEIF/AVIF/CR3/RAF/ORF/RW2/WebP）。
- **内嵌 JPEG 提取**（`EmbeddedPreviewExtractor`）：遍历 TIFF IFD 链（大小端、ORF/RW2 魔数），收集 `JPEGInterchangeFormat/Length (0x0201/0x0202)` 与 JPEG 压缩的 Strip `(0x0111/0x0117)`，用 JPEG SOF 读出尺寸后取像素数最大的一张；RAF 读第 84/88 字节的偏移与长度。lumen-raw 在 LibRaw 打不开文件（Sony *Compressed RAW 2*，ILCE-7M5）时用 ExifTool 取内嵌 JPEG；这里改为纯托管解析，零外部依赖，A7M5 提取预览约 4 ms。
- **16-bit 线性 DNG**（`LinearDngReader`）：读取未压缩的 16-bit RGB/LinearRaw DNG Strip（Predictor 1/2），有 `ColorMatrix1` 时先做原色转换，再用 64K 查找表做 sRGB 传递曲线，并缩放到长边 3840 px 用于预览——对应 lumen-raw 的 `dng.py` / `to_srgb_primaries`。
- **LibRaw**（`Sdcb.LibRaw` 0.21.1.7 + `Sdcb.LibRaw.runtime.win64`）：从插件目录 `libraw\` 预加载原生库（`libraw.dll` 由 `raw_r.dll` 改名以匹配 P/Invoke 名，另带 `jpeg8.dll`、`lcms2.dll`、`zlib1.dll`）；先尝试 `ExportThumbnail`，再尝试半尺寸 `DcrawProcess`。
- **HEIF/AVIF**（`HeifDecoder`）：约 10 个 libheif C API 的 P/Invoke，调用 `libheif\libheif.dll`（来自 `FileOnQ.Imaging.Heif` 1.0.1 的原生文件，配 `libde265.dll` 解码 HEVC、`dav1d.dll` 解码 AV1，合计约 2 MB），失败时回退 WIC。
- **Canon CR3 HEVC**（`Cr3HevcPreview`）：在前 4 MiB 中查找带 `hvcC` 负载的 `PRVW` / `THMB` 盒，把 `hvcC` 参数集与 `IMGD` 图像 NAL 单元拼成 NAL 列表，用 `libde265.dll`（随包已带；`de265_start_worker_threads` 最多 4 个工作线程，失败则单线程重试）解码，再将平面 Y'CbCr 直接转成 sRGB——BT.2020 PQ → SDR 采用 BT.2408 的 203 nit 参考白与高光滚降，公式与 lumen-raw 的 `previews.py` 相同。
- **多核调度与大图性能**：HEVC 工作线程（≤ 4）；`LinearDngReader` 把输出行分给多个核心、每个工作线程独立 FileStream 与 Strip 缓存；WPF 的 `BitmapImage` / `BitmapDecoder` / `TransformedBitmap` 解码放在插件的后台 `Task` 中完成并冻结后才交给 UI 线程赋值；超过 3840 px 长边的 WIC 原图直接按 3840 px 解码；`PreviewPipeline.Build` 接受 `CancellationToken`，快速切换文件时丢弃过期任务。
- **EXIF**（`ExifReader`）：MetadataExtractor 2.8.1 读取 EXIF / GPS / Sony MakerNote / HEIF 元数据；常见枚举做了中文化；Sony `SonyRawFileType`（SubIFD tag `0x7000`）映射为 `Sony Lossless Compressed RAW 2` 等文本；位深取 SubIFD `BitsPerSample`。
- **体积**：安装包约 3.8 MB（LibRaw 与 libheif 原生库各约 2 MB）；不需要 Magick.NET（QuickLook 自带 ImageViewer 用的那个约 100 MB）。

## 项目结构

```
quicklook-photo-exif-preview/
├── src/
│   ├── PhotoExifPreview.Core/              # 跨平台核心库（netstandard2.0 + net8.0）
│   │   ├── PhotoFormats.cs                 # 扩展名 / 魔数路由
│   │   ├── JpegProbe.cs                    # JPEG SOF 尺寸与 APP1 Orientation
│   │   ├── EmbeddedPreviewExtractor.cs     # TIFF IFD / RAF 内嵌 JPEG 提取
│   │   ├── LinearDngReader.cs              # 16-bit 线性 RGB DNG 读取器（按行并行解码）
│   │   ├── Cr3HevcPreview.cs               # CR3 HEVC 盒解析 + libde265 + PQ→SDR
│   │   ├── LibRawDecoder.cs                # Sdcb.LibRaw 封装 + 原生库预加载
│   │   ├── HeifDecoder.cs                  # libheif P/Invoke
│   │   ├── ExifReader.cs / PhotoMetadata.cs
│   │   └── PreviewPipeline.cs              # 分层预览决策与方向合并规则
│   ├── QuickLook.Plugin.PhotoExifPreview/  # net462 WPF 插件（无 XAML）
│   │   ├── Plugin.cs                       # IViewer 实现
│   │   ├── PreviewSizing.cs                # 窗口自适应尺寸
│   │   └── PhotoPreviewPanel.cs            # 图片区 + EXIF 面板
│   └── PhotoExifPreview.Cli/               # 控制台验证工具（photoexif）
├── tests/PhotoExifPreview.Tests/           # xUnit 测试（92 项）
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
└── README.zh-CN.md
```

## 从源码构建与测试

只需要 .NET 8 SDK（macOS / Linux / Windows 均可）：

```bash
# 1. 单元测试（合成样例）
dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj

# 2. 用你自己的 Sony ARW 做端到端冒烟测试（文件不会被提交）
PHOTOEXIF_TEST_ARW="/path/to/A7V06409.ARW" \
  dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj

# 3. 命令行验证任意照片：打印 EXIF、写出预览图与报告
dotnet run --project src/PhotoExifPreview.Cli -- /path/to/photo.ARW --out-dir out --all-tags
#    加 --lang en 可输出英文报告与 EXIF 标签

# 4. 打包 .qlplugin（输出到 artifacts/）
./packaging/pack.sh
```

在 Windows 上运行 CLI 验证 LibRaw / libheif 路径时，可以把解压后的包目录中的原生库路径传给环境变量：
`PHOTOEXIF_LIBRAW_DIR=...\libraw`、`PHOTOEXIF_LIBHEIF_DIR=...\libheif`。

### 本地验证记录（macOS 交叉构建）

- `dotnet test`：**92 / 92 通过**（合成 ARW/CR2/NEF/RAF TIFF 结构、内嵌 JPEG 提取、EXIF 解析、方向规则、16-bit 线性 DNG 解码的 Strip / Predictor / 缩放 / ColorMatrix1 与并行行解码、CR3 HEVC 盒解析、HEVC Y'CbCr → sRGB 与 PQ → SDR 色彩转换（参考值取自 lumen-raw 的数学）、任务取消、libheif 不可用回退）。
- 真实样片 CLI 验证：
  - Sony A7M5 `A7V06409.ARW`（41 MB，14-bit，Sony Lossless Compressed RAW 2）→ `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸`；EXIF：`1/250 s · f/4 · ISO 100 · 200 mm · 0 EV · Sony ILCE-7M5 · FE 70-200mm F4 Macro G OSS II · 2026-11-29 16:48:57.865 (UTC+08:00)`；
  - Canon EOS 7D `IMG_0170.CR2` → `TIFF JPEG Strip · 5184 × 3456 · 全尺寸 · 应用方向 6`；
  - iPhone 17 Pro Max DNG → `TIFF JPEG Strip · 4032 × 3024 · 全尺寸 · 应用方向 6`；
  - 机内 JPEG 与 HEIC（EXIF 读取）。
- **未在 macOS 上运行的部分**：WPF 插件界面与 Windows 原生库（LibRaw / libheif）需要在 Windows 上实测，见下方清单。

## Windows 实测清单

1. 双击 `QuickLook.Plugin.PhotoExifPreview-1.2.13.qlplugin` → QuickLook 弹出安装面板 → 安装 → 退出并重启 QuickLook。
2. 选中一张 A7M5 的 **ARW** 按空格：
   - 画面方向正确、满幅 3:2，无黑边、无裁切错位；
   - 左下角徽标显示 `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2`；
   - 右侧面板出现快门 / 光圈 / ISO / 焦距 / 曝光补偿卡片，相机 `Sony ILCE-7M5`、镜头、拍摄时间；点击「全部 EXIF 标签」可展开完整列表。
3. 竖拍 ARW（如果相机方向传感器生效）：照片应竖直显示，不被二次旋转。
4. 机内设为「压缩 RAW」（有损，ARW 6.0）的 ARW：同样应显示全尺寸内嵌 JPEG 预览。
5. 按 `I` 键 / 点击右上角按钮切换信息面板；拖动窗口大小，图片应保持比例。
6. 预览 JPEG / HEIC / PNG / TIFF：图像正常、EXIF 面板正常；HEIC 即使没装商店扩展也应能显示（由内置 libheif 解码）。
7. 异常时请查看 QuickLook 日志 `%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log`，或把界面上的错误文字截图反馈。

## 已知限制

- 原生库（LibRaw / libheif / libde265）仅提供 **Windows x64** 版本；ARM64 或 x86 宿主会自动回退到内嵌 JPEG / WIC，此时 CR3 等依赖 LibRaw 的格式可能无法预览。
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

本项目代码以 [MIT License](LICENSE) 发布；随包分发的第三方组件及其许可详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
