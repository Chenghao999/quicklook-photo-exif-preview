# 支持说明 · Photo Pro

[English](SUPPORT.md) | **简体中文**

状态：v1.15.0（2026-12-23）。本文档是插件支持范围的统一说明：支持什么、每种格式怎么处理、不支持什么。另见[测试计划](TESTING.zh-CN.md)与[后续修改计划](ROADMAP.zh-CN.md)。

## 1. 定位

一个 Windows 版 QuickLook 查看插件（.NET Framework 4.6.2，`IViewer`，优先级 20），接管照片格式并提供：

1. 照片 / 相机 RAW 的快速预览（优先使用相机内嵌 JPEG）；
2. 右侧完整的 EXIF 信息面板。

只读预览软件，不做图像编辑和导出（只有星级评分会写入 `.xmp` 附件）。非照片类文件（文档、压缩包、视频、SVG/PSD 等）仍由 QuickLook 自带插件处理。

## 2. 平台与宿主

| 项目 | 支持情况 | 说明 |
| --- | --- | --- |
| 操作系统 | Windows 10 / 11 **x64、x86、ARM64** | 三种架构均随包提供原生库；无对应二进制的架构回退到内嵌 JPEG / WIC |
| 宿主 | QuickLook 4.6.0 | 基于 `QuickLook.Common` 4.6.0 编译；更早的 4.x 未验证 |
| 运行时 | .NET Framework 4.6.2+ | Windows 10/11 自带 4.8 |
| VC++ 运行库 | 建议安装 Microsoft Visual C++ 2015–2022 x64 | 仅 LibRaw / libheif 原生 DLL 需要 |
| 安装包 | `.qlplugin`（含 `QuickLook.Plugin.Metadata.config` 的 zip），约 3.8 MB | 双击安装，或解压 `.zip` 手动安装 |
| UI languages | 29 language blocks in the shipped `Translations.config` (same set as QuickLook); English / 简体中文 / 繁體中文 translated, other 26 languages machine-translated (first pass); read via QuickLook.Common `TranslationHelper` with the plugin's own file path; fallback exact → parent → en → key; Chinese Windows fallback via `InstalledUICulture` / `GetUserDefaultUILanguage()` |

## 3. 相机 RAW 格式

RAW 的预览分层管线（所有 RAW 都按这个顺序尝试）：

| 层级 | 做法 | 通常处理的文件 |
| --- | --- | --- |
| 1 | 直接解析容器取内嵌 JPEG：TIFF IFD 链的 `0x0201/0x0202`（JpgFromRaw / PreviewImage）与 `0x0111/0x0117` JPEG Strip（Compression 6/7）；Fujifilm RAF 头（第 84 字节 JPEG 偏移、第 88 字节长度）；Canon CR3 在 CRX 容器内的 `PRVW` 盒 payload 为 JPEG（`FF D8 …`）时直接提取。按像素数取最大的一张。 | Sony ARW/SR2/SRF、Canon CR2、**带 JPEG 预览的 Canon CR3（任意机型）**、Nikon NEF/NRW、Pentax PEF、Samsung SRW、Leica RWL、Hasselblad 3FR/FFF、Epson ERF、Kodak DCR/KDC、DNG、Fujifilm RAF |
| 1b | 内置 `LinearDngReader`：未压缩 16-bit RGB / LinearRaw DNG（3 × 16-bit 采样、Predictor 1/2、Strip），线性 → sRGB 传递曲线，`ColorMatrix1` 原色 → sRGB。输出行按核心并行解码。 | LUMEN RAW 导出的线性 DNG、其他线性 RGB DNG 导出 |
| 1c | `Cr3HevcPreview`：对 `.cr3` 解析 `PRVW` / `THMB` 盒（`hvcC` + `IMGD` + `colr`），用随包的 `libde265`（最多 4 个工作线程）解码 HEVC 码流，平面 Y'CbCr → sRGB；BT.2020 **HDR PQ → SDR** 色调映射与 lumen-raw（`previews.py`）一致 | 以 HDR PQ 拍摄的 Canon CR3（如 EOS R5 Mark II HDR 模式） |
| 1d | `Raw23Decoder`：随包的 **LibRaw 202611 快照**桥接库 `raw23_bridge.dll`（由官方 LibRaw 202611 源码自行构建，见 `tools/raw23/`）半尺寸传感器解码，输出线性相机 RGB → 按相机色彩矩阵转换到 sRGB；只接受 ARW6（`sony_arw6_load_raw`）与尼康高效率（`nikon_he_load_raw`）；无法解码时回退内嵌 JPEG / 后续层并提示 | Sony Alpha 7 V 压缩 RAW 2 / HQ（ARW6）；Nikon 高效率 / 高效率★ NEF（实测 Z50 II、Z5 II、Z8） |
| 2 | LibRaw 0.21.1（`Sdcb.LibRaw`）内嵌缩略图（`ExportThumbnail`，在索引 0–3 中取最大） | Canon CR3 / CRW、Olympus ORF、Panasonic RW2、Minolta MRW、Phase One IIQ、Leaf MOS、Mamiya MEF，以及没有标准 TIFF 预览的 RAW |
| 3 | LibRaw 半尺寸传感器解码（相机白平衡、8-bit sRGB） | 没有可用内嵌预览的 RAW |
| 4 | Windows WIC 直接解码原始文件 | 已安装 Microsoft Raw Image Extension 时，或 TIFF 可读的 RAW 容器 |

方向规则：优先用内嵌 JPEG 自带的 EXIF Orientation；没有时用 RAW 的 Orientation，但若预览形状已经和竖直后的照片一致则不重复旋转（与 lumen-raw 的 `thumb_flip` / `already_upright` 等价）。

色彩管理：内嵌 ICC 配置文件（JPEG APP2 `ICC_PROFILE` 分段、HEIC/HEIF/AVIF `colr` 盒 `prof` / `rICC`）优先；没有内嵌 ICC 但 EXIF ColorSpace = Adobe RGB（或 Interoperability Index = R03）时使用内置生成的 Adobe RGB (1998) ICC v4。支持 ICC v2/v4 矩阵/TRC RGB 配置文件（`curv` / `para`），sRGB 等效的配置跳过转换，LUT 类（A2B）配置暂不转换。可见预览统一转换到 sRGB 显示：界面解码路径（原图 WIC、RAW 内嵌 JPEG）由 WPF `ColorConvertedBitmap` 转换，libheif 像素路径由 Core 转换；来源徽标追加 `Display P3 → sRGB` / `Adobe RGB → sRGB`。

| 品牌 | 扩展名 | 主要预览路径 | 状态 |
| --- | --- | --- | --- |
| **Sony** | `.arw` `.sr2` `.srf` | 内嵌 JPEG（JpgFromRaw / PreviewImage）→ LibRaw 202611 快照（ARW6）→ LibRaw 0.21 → WIC | ✅ **Alpha 7 V / ILCE-7M5 真实样片验证**：14-bit、`Sony Lossless Compressed RAW 2`、JpgFromRaw 7008 × 4672。有损 `Compressed RAW 2`（ARW 6.0）优先走全尺寸内嵌 JPEG；内嵌预览不可用时由 LibRaw 202611 快照解码 ARW6 传感器数据（压缩 RAW 2 / HQ）。其他 Sony 机身同一路径，未逐一验证。 |
| **Canon** | `.cr2` `.cr3` `.crw` | CR2：TIFF JPEG Strip → LibRaw。CR3：JPEG `PRVW` 盒直接提取 → 有 HEVC 预览时走 libde265 → 否则 LibRaw 缩略图 → 半尺寸解码。CRW：LibRaw | ✅ CR2 用真实样片验证（5184 × 3456、方向 6；v1.2.1 也在 Windows 上验证正常）。✅ CR3 JPEG `PRVW` 用真实样片验证（32.3 MP，1620 × 1080 预览，方向 8）。✅ CR3 HEVC HDR-PQ 解码已实现并有单元测试（盒解析、PQ→SDR 参考值）；待真实 HDR-PQ CR3 样片验证。 |
| **Nikon** | `.nef` `.nrw` | 内嵌 JPEG → LibRaw 202611 快照（高效率 / 高效率★）→ LibRaw 0.21 → WIC | 高效率 / 高效率★ NEF 由 LibRaw 202611 快照解码传感器数据并转换到 sRGB，**实测 Z50 II、Z5 II、Z8**；无法解码时回退全尺寸内嵌 JPEG 并提示。其他机型尚未逐一验证。 |
| **Fujifilm** | `.raf` | RAF 头部内嵌 JPEG → LibRaw | 含 X-Trans 机型（同一内嵌 JPEG 路径）。尚未逐一验证。 |
| **Panasonic** | `.rw2` `.raw` | LibRaw 缩略图 → 半尺寸解码 → WIC | 预览在 Panasonic 厂商注释里，由 LibRaw 处理。尚未逐一验证。 |
| **Olympus / OM System** | `.orf` | LibRaw 缩略图 → 半尺寸解码 → WIC | 路由与 TIFF 读取器识别 ORF 魔数（`IIRO`/`IIRS`/`MMOR`）。尚未逐一验证。 |
| **Pentax** | `.pef` | 内嵌 JPEG → LibRaw → WIC | 尚未逐一验证。 |
| **Samsung** | `.srw` | 内嵌 JPEG → LibRaw → WIC | 尚未逐一验证。 |
| **Leica** | `.rwl` `.dng` | DNG 路径（内嵌 JPEG → 线性 DNG 读取器 → LibRaw） | 尚未逐一验证。 |
| **Hasselblad** | `.3fr` `.fff` | 有内嵌 JPEG 时优先 → LibRaw → WIC | 尚未逐一验证。 |
| **Phase One / Leaf / Mamiya** | `.iiq` `.mos` `.mef` | 有内嵌 JPEG 时优先 → LibRaw → WIC | 尚未逐一验证。 |
| **Epson** | `.erf` | 内嵌 JPEG → LibRaw → WIC | 尚未逐一验证。 |
| **Minolta** | `.mrw` | LibRaw 缩略图 → 半尺寸解码 → WIC | 尚未逐一验证。 |
| **Kodak** | `.dcr` `.kdc` | 内嵌 JPEG → LibRaw → WIC | 尚未逐一验证。 |
| **DNG**（Adobe、Apple、手机厂商、LUMEN RAW…） | `.dng` | 内嵌 JPEG → 16-bit 线性 DNG 读取器 → LibRaw → WIC | ✅ 真实 iPhone DNG 验证（4032 × 3024、方向 6）。✅ 16-bit 线性 DNG 有单元测试覆盖。 |

扩展名集合与 lumen-raw 的 RAW 列表一致（`arw sr2 srf crw cr2 cr3 nef nrw raf rw2 raw orf pef srw rwl 3fr fff iiq mos mef erf mrw dcr kdc dng`）。

## 4. 标准图片格式

| 格式 | 扩展名 | 解码器 | EXIF 面板 |
| --- | --- | --- | --- |
| JPEG | `.jpg` `.jpeg` `.jpe` `.jfif` | Windows WIC（原始文件） | ✅ |
| PNG | `.png` | Windows WIC | ✅ |
| TIFF（含 16-bit） | `.tif` `.tiff` | Windows WIC | ✅ |
| BMP | `.bmp` | Windows WIC | ✅ |
| GIF（仅第一帧） | `.gif` | Windows WIC | ✅ |
| WebP | `.webp` | Windows WIC（WebP 图像扩展） | ✅ |
| HEIC / HEIF | `.heic` `.heif` `.hif` | 内置 libheif（libde265）→ Windows WIC；HDR：PQ/HLG 主图 → SDR 色调映射，Apple HDR gain map 显示 SDR 基础图并报告 HDR 元数据 | ✅（真实 HEIC 的 EXIF 与 Apple HDR gain map 元数据已验证） |
| AVIF | `.avif` | 内置 libheif + dav1d → Windows WIC | ✅ |
| 无扩展名照片文件 | — | 魔数识别（JPEG/PNG/TIFF/ORF/RW2/RAF/HEIF/AVIF/CR3/WebP） | ✅ |

- **360° 全景**：XMP GPano 等距柱状 JPG/JPEG、Insta360 `.insp`/`.lrv`/`.insv`（需同名 `.lrv`）由 WebView2 + Photo Sphere Viewer/three.js 显示为可交互球面（调用相机运动数据摆平地平线）。

### 设计工程文件（只读，预览版 4.1.0-beta.5）

| 格式 | 扩展名 | 预览 | 文档面板 |
| --- | --- | --- | --- |
| Photoshop | `.psd` `.psb` `.psdt` | 解码合并后的合成图像为 RGB（原始 / PackBits RLE / ZIP（含 16 位与 32 位预测）；RGB、灰度、CMYK、索引色、位图（置位为黑）、双色调、Lab；8 / 16 / 32 位；解码时抽稀到 3840 px）。多通道文件回退到内嵌 JPEG 缩略图（资源 1036）。 | 颜色模式、位深、通道数、图层数、分辨率（DPI）、尺寸、ICC 配置文件、XMP 标题 / 作者 / 版权 / 软件 / 创建 / 修改日期；「图层」区最多列出 50 个图层名称（优先 Unicode `luni` 名称，不透明度低于 100% 时显示，跳过组分隔记录） |
| Illustrator | `.ai`（PDF 兼容） | 最大的一张内嵌 JPEG（DCTDecode XObject）；纯矢量文件只显示文档信息（XMP 支持明文与 Flate 压缩的元数据流） | 尺寸、格式、文件大小、XMP 软件（Creative Cloud 版本）、标题 / 作者 / 版权 / 日期 |
| Lightroom 目录 | `.lrcat`（SQLite） | 无图片——只显示摘要提示 | 目录版本、照片数、文件夹数、收藏夹数、格式、文件大小 |
| Krita | `.kra` | `mergedimage.png`（或 `preview.png`） | 尺寸、图层数、格式、文件大小、Krita 版本 |
| Sketch | `.sketch` | `previews/preview.png` | 尺寸、格式、文件大小、Sketch 版本 |

- 工程文件严格只读；照片缓存格式版本为 11。
- 工程文件预览隐藏评分行、直方图、拍摄参数卡片以及「没有 EXIF 拍摄数据」提示；面板只列出文档信息。

## 5. EXIF 面板内容

- **参数卡片**：快门速度、光圈、ISO、焦距、曝光补偿。
- **拍摄参数**：曝光程序、曝光模式、测光模式、闪光灯、白平衡 / 光源、35mm 等效焦距、最大光圈、亮度值（APEX）、快门速度值（APEX）、光圈值（APEX）、数字变焦、场景拍摄类型、自定义处理、对比度 / 饱和度 / 锐度。
- **器材**：相机品牌与型号、镜头、镜头制造商 / 规格 / 序列号、机身序列号、相机所有者。
- **图像与文件**：像素尺寸（MP）、位深、Sony RAW 压缩类型、色彩空间、ICC 配置文件（无内嵌 ICC 但 EXIF 标记 Adobe RGB 时显示 `Adobe RGB（EXIF 标记）`）、方向、软件 / 固件、文件格式、文件大小、EXIF 版本。
- **时间**：拍摄时间（含亚秒与时区）、数字化时间、EXIF 修改时间、时区。
- **位置**：由 GPS 坐标离线解析的国家、省/州、城市与区 / 街道（见下）：英文界面显示英文；简体 / 繁体中文界面下**所有国家的国家与省/州一级显示中文**，中国大陆与港澳台进一步显示中文城市 / 区街道（台湾 = 台湾省 / 台灣省，香港 = 香港特别行政区 / 香港特別行政區，澳门 = 澳门特别行政区 / 澳門特別行政區，均归属 中国）；其他国家城市 / 区街道有意保留英文原名（字面翻译与当地人、游客、中文网络习惯叫法不符，如 Auckland City、Mission Bay）。另含纬度、经度、海拔（有 GPS 时）。
- **作者与版权**：作者、版权、图像描述、用户注释。
- **IPTC**（有 IPTC 目录时，如 JPEG APP13）：标题、提要、说明、关键词、作者 / 署名、作者头衔、鸣谢、来源机构、版权声明、创作日期、国家、省/州、城市。
- **GPS 方向 / 目标字段**（有 GPS 时）：拍摄方向（`GPSImgDirection`，标注真北 / 磁北）、目标纬度 / 经度、目标方位（`GPSDestBearing`）、目标距离、轨迹方向（`GPSTrack`）、速度（`GPSSpeed`，km/h / mph / kn）。
- **Sony Lens ID**：`SonyLensIds` 将 MakerNote 数字 Lens ID（0xB027，65535 除外）映射为镜头名（ExifTool Sony/Minolta LensType 表），仅在缺少 `LensModel` 时作为镜头显示，并在「器材」中显示 `Lens ID (Sony)` 行。
- **全部 EXIF 标签（N）**：MetadataExtractor 读到的所有目录与标签（含 Sony 厂商注释、GPS、文件信息）。
- **直方图**：位于右侧面板**机型与镜头行下方**，从预览位图采样；按 `H` 或右上角「直方图 (H)」显示 / 隐藏；直方图右上角按钮可在「RGB 三色」（RGB + 亮度）与「纯白」（仅亮度）之间切换。默认关闭，显示状态与色彩模式都通过 QuickLook 设置记住。
- 枚举标签（曝光程序、测光、闪光灯、白平衡…）随界面语言本地化；解析出的地名在中文界面下对全部国家 / 省州显示中文，中国大陆与港澳台还显示中文城市 / 区街道，其他国家城市 / 区街道保留英文原名。
- **逆地理编码**：使用内嵌数据集（不联网）。25 km 内人口最多的居民点（GeoNames `cities500`）为城市，同时给出 admin1 省/州与国家；同一省/州内最近的本地地点为区 / 街道（如杭州 `Mishixiang`、纽约 `Tribeca`、东京 `Eifuku`）。25 km 内没有任何居民点的偏远地区，会继续在 150 km 内找最近的有常住人口的居民点，给出 admin1 省/州与近似城市，并把该省/州内最近的本地地点作为区 / 街道（如 `Yunnan / Jianshui / Guishan`）；再远则用 0.25° 的 Natural Earth 国家栅格只给出国家。中文名由原始 GeoNames 数据生成（国家与省/州取自 alternateNamesV2，中国大陆与港澳台城市取自 cities500 内嵌中文别名与官方省名表，OpenCC 繁体转换），不增删点集；最近点属于港澳台时会在本地区内选城市。数据集在第一次遇到 GPS 照片时才解压加载。数据来源：[GeoNames](https://www.geonames.org/)（CC BY 4.0）与 Natural Earth（公有领域）；可用 `tools/geonames/build_geo_data.py` 重新生成（见 `THIRD-PARTY-NOTICES.md`）。

## 6. 不接管的 QuickLook 功能

- 插件只声明照片 / RAW 扩展名，以及无扩展名但魔数为照片的文件。
- SVG、PSD、HDR、EXR、JPEG 2000、JXL、JXR、DICOM、动图 GIF/WebP/APNG 仍由 QuickLook 自带 ImageViewer 或其他插件处理。
- QuickLook 的文档 / 压缩包 / 视频 / 音频预览不受影响。

## 7. 不支持 / 已知限制

| 项目 | 状态 / 变通 |
| --- | --- |
| Sigma X3F、GoPro GPR、ARRI RAW | 不支持（与 lumen-raw 列出的三个相同） |
| Canon CR3 的 HDR-PQ HEVC 预览 | 已用随包的 libde265（工作线程）解码并做 PQ → SDR；目前用合成码流做了单元测试，等待真实 HDR-PQ CR3 样片确认 |
| 无对应原生库架构上的 RAW | LibRaw / libheif / libde265 随包提供 x64、x86、ARM64；其余架构内嵌 JPEG 预览仍可用，依赖 LibRaw 的格式与 CR3 HEVC 可能无法预览 |
| 动图 GIF / WebP / HEIC 序列 | 只显示第一帧（聚焦静态照片） |
| WebP | 需要 Windows WIC 的 WebP 解码器 |
| 预览分辨率 | 显示解码上限为 3840 px 长边（仅预览；不影响 EXIF 读取） |
| 缺少 VC++ 2015–2022 x64 运行库 | LibRaw / libheif / libde265 路径失败并在面板提示；内嵌 JPEG 路径仍可用 |
| 反向地理编码的国界精度 | 25 km 内按最近居民点 / 人口规则判断国家与省州，不是真实国界：飞地和小国（梵蒂冈、圣马力诺、摩纳哥）以及边境地区可能归错（例如梵蒂冈城点会把部分罗马照片识别为 Vatican）；详见路线图中的说明与 Immich 上游 issue #34509 |
| 界面语言 | 随包 `Translations.config` 的 29 个语言块（English / 简体中文 / 繁體中文为源码翻译，其余 26 种为完整机器翻译（第一版））；经 QuickLook.Common `TranslationHelper` 显式路径读取；回退 精确 → 父语言 → en → 键名 |
| 导出 / 图片编辑 | 不在范围内——只做预览；唯一会写入的是星级评分，保存到照片旁的 `.xmp` 附件 |
| 设计工程文件 | 对 `.psd` / `.psb` / `.psdt`、PDF 兼容的 `.ai`、`.lrcat`、`.kra`、`.sketch` 提供只读预览。不支持：SVG、GIMP `.xcf`、Affinity `.afphoto`、InDesign `.indd`、Clip Studio `.clip`、Procreate、`.lrprev` 预览缓存、旧版 EPS `.ai`；纯矢量 `.ai` 只显示文档信息、没有图片 |

## 8. 性能与多核调度

| 机制 | 位置 | 说明 |
| --- | --- | --- |
| HEVC 解码 | `Cr3HevcPreview.TryDecode` | `de265_start_worker_threads` 使用 `min(ProcessorCount − 1, 4)` 个工作线程（最多 4 个）；工作线程模式未产出图像时自动单线程重试 |
| 16-bit 线性 DNG | `LinearDngReader` | 预览像素 ≥ 200 000 时，输出行按 `min(ProcessorCount, outHeight / 64)` 分给多个工作线程；每个线程独立 FileStream 与 Strip 缓存，写入互不重叠的行 |
| 界面响应 | `Plugin.View` / `PhotoPreviewPanel.RenderBitmap` | EXIF、容器解析、LibRaw / libheif / libde265 解码以及 WPF 位图解码（BitmapImage / BitmapDecoder / TransformedBitmap，冻结）全部在同一个后台 Task 中完成；UI 线程只负责赋值为冻结位图 |
| 超大图片 | `RenderBitmap` / 内嵌 JPEG 路径 | 显示解码上限 3840 px 长边（JPEG 用 `DecodePixelWidth/Height`，WIC 原图走 BitmapImage 并带回退，线性 DNG 直接输出 ≤ 3840 px）；EXIF 读取不受影响 |
| 快速切换文件 | `PreviewPipeline.Build(..., CancellationToken)` | QuickLook 取消上一个预览的令牌；管线在解码阶段之间检查取消，插件在触碰 UI 前丢弃过期任务的结果 |
| 原生库加载 | 各解码器 | LibRaw / libheif / libde265 均在首次使用时才加载，不拖慢 QuickLook 启动 |
