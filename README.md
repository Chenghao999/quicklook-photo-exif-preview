# QuickLook Photo EXIF Preview

一款给 Windows [QuickLook](https://github.com/QL-Win/QuickLook) 用的照片预览插件：**按空格就能看照片，包括各品牌 RAW，并在旁边完整展示 EXIF 拍摄信息。** 优先适配 Sony A7M5（ILCE-7M5 / ARW）。

[![Release](https://img.shields.io/github/v/release/Chenghao999/quicklook-photo-exif-preview)](https://github.com/Chenghao999/quicklook-photo-exif-preview/releases)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

---

## 作者的话

我是一个摄影爱好者，主力机是 **Sony A7M5**。平时选片喜欢在资源管理器里选中照片直接按空格过片，但 QuickLook 自带的 Image Viewer 只是把图画出来：看不到快门、光圈、ISO、镜头这些拍摄参数，对 A7M5 这种新机身的 ARW 支持也不够理想——缩略图偏小、画面尺寸不对，或者干脆打不开。

所以我做了这个插件：**空格看大图的同时，把拍摄参数和完整 EXIF 放在右侧面板里**，不用为了查一个参数再去开修图软件或资源管理器属性。因为我自己用 A7M5，所以 Sony ARW 是第一优先级，其余品牌逐步适配。

## 功能特性

- **按空格预览照片 + EXIF 面板**：支持 JPEG / PNG / TIFF / BMP / GIF / WebP / HEIC / HEIF / AVIF，以及 Sony ARW、Canon CR2/CR3、Nikon NEF、Fujifilm RAF、DNG 等主流 RAW。
- **Sony A7M5 优先适配**：
  - A7M5 的 ARW 是 **14-bit**，且新固件使用 *Lossless Compressed RAW 2* / *Compressed RAW 2*（ARW 6.0）等新压缩格式，旧版 LibRaw 并不认识；
  - 本插件直接解析 ARW 的 TIFF IFD 链，取出相机写入的**全尺寸内嵌 JPEG（JpgFromRaw，7008 × 4672）**作为预览——无需等待传感器解码，不会出现 7168×5120 的块网格黑边，对 LibRaw 打不开的 *Compressed RAW 2* 同样有效；
  - 面板里会显示位深（14 bit）和 Sony 的 RAW 压缩类型（如 `Sony Lossless Compressed RAW 2`）。
- **拍摄参数一屏可见**：右侧面板顶部用「参数卡片」展示 快门 / 光圈 / ISO / 焦距 / 曝光补偿，下面按分组列出：拍摄参数、器材、图像与文件、时间、位置（有 GPS 时）、作者与版权，以及可展开的「全部 EXIF 标签」。
- **自动纠正方向**：完整支持 EXIF Orientation 1–8（含旋转与镜像），并按 lumen-raw 的同款规则处理「内嵌 JPEG 自带方向」与「RAW 自身方向」的合并。
- **HEIF/HEIC/AVIF 自带解码**：内置 libheif + libde265 + dav1d，不依赖 Microsoft Store 的 HEIF/HEVC 扩展；失败时回退系统 WIC。
- **顺手的小交互**：按 `I` 或点击右上角按钮隐藏/显示 EXIF 面板；面板可滚动；窗口按照片比例自适应；左下角徽标显示预览来源与耗时。

## 截图 / 效果

```
┌──────────────────────────────────────────────┬────────────────────────────┐
│                                              │  A7V06409.ARW              │
│                                              │  ARW · RAW · 39.3 MB       │
│                                              │  ┌──────┐┌──────┐┌──────┐  │
│              照 片 预 览 区                  │  │1/250s││ f/4  ││ISO100│  │
│          （适应窗口，高质量缩放）            │  │ 快门 ││ 光圈 ││ ISO  │  │
│                                              │  └──────┘└──────┘└──────┘  │
│                                              │  焦距 200 mm · 曝光补偿 0EV│
│                                              │  Sony ILCE-7M5             │
│  ┌────────────────────────────────────────┐  │  FE 70-200mm F4 Macro ...  │
│  │ 相机内嵌 JPEG · JpgFromRaw · 7008×4672 │  │  ── 拍摄参数 ──            │
│  │ · 14-bit · Sony Lossless Compressed …  │  │  快门速度     1/250 s      │
│  └────────────────────────────────────────┘  │  光圈         f/4          │
│                                   [隐藏信息] │  ...                       │
└──────────────────────────────────────────────┴────────────────────────────┘
```

## 安装

1. 打开 [Releases](https://github.com/Chenghao999/quicklook-photo-exif-preview/releases)，下载 `QuickLook.Plugin.PhotoExifPreview-1.0.0.qlplugin`。
2. **双击**该文件（或在资源管理器中选中后按空格），QuickLook 会弹出插件安装面板，点击安装。
3. 右键系统托盘里的 QuickLook 图标 → **Quit**，然后重新启动 QuickLook。
4. 在资源管理器里选中照片按空格即可。

**手动安装**：把 `QuickLook.Plugin.PhotoExifPreview-1.0.0.zip` 解压到

```
%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\QuickLook.Plugin.PhotoExifPreview\
```

（便携版 QuickLook 则是其程序目录下的 `UserData\QuickLook.Plugin\QuickLook.Plugin.PhotoExifPreview\`），然后重启 QuickLook。

**卸载**：删除上述 `QuickLook.Plugin.PhotoExifPreview` 文件夹，重启 QuickLook。

**运行要求**

- Windows 10 / 11 **x64**（Windows ARM64 可用，但原生库不可用时会自动回退到内嵌 JPEG / WIC）
- [QuickLook](https://github.com/QL-Win/QuickLook) 4.6.0（在 4.6.0 上开发与构建；更早的 4.x 版本理论上兼容，未验证）
- .NET Framework 4.6.2 或更高（Windows 10/11 自带 4.8）
- 建议安装 **Microsoft Visual C++ 2015–2022 x64 运行库**（LibRaw 原生库需要；只影响需要 LibRaw 的 RAW 格式，Sony ARW / CR2 / NEF / DNG / RAF 的内嵌 JPEG 路径不依赖它）

## 使用说明

- 选中照片按 **空格**：左侧显示照片，右侧显示 EXIF 信息。
- 面板顶部：文件名、格式、大小；快门 / 光圈 / ISO / 焦距 / 曝光补偿参数卡片；相机与镜头。
- 中段分组：**拍摄参数**（曝光程序、曝光模式、测光、闪光灯、白平衡、最大光圈、亮度值、对比度/饱和度/锐度等）、**器材**（机身序列号、镜头规格与序列号等）、**图像与文件**（有效像素尺寸、位深、RAW 压缩格式、色彩空间、固件、EXIF 版本）、**时间**（含亚秒与时区）、**位置**（相机 GPS）、**作者与版权**。
- 底部「**全部 EXIF 标签（N）**」：点击展开 MetadataExtractor 读到的所有目录与标签（含 Sony MakerNote、GPS、文件信息等）。
- 按 **`I`**（预览窗口需处于激活状态，例如点一下图片或面板）或点击右上角「隐藏信息」：收起右侧面板只看图。
- 左下角徽标会写明预览来源，例如 `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2 · 520 ms`。

## 适配说明

Sony ARW（A7M5）为第一优先级；所有 RAW 采用与 [lumen-raw](https://github.com/hety0211/lumen-raw) 相同的**分层策略**：

| 层级 | 做法 | 适用 |
| --- | --- | --- |
| 1 | 直接解析 TIFF IFD 链（`0x0201/0x0202`、`0x0111/0x0117`）或 RAF 头，取**最大内嵌 JPEG** | Sony ARW（JpgFromRaw）、Canon CR2、Nikon NEF、DNG、Pentax PEF、Fujifilm RAF… |
| 2 | LibRaw 缩略图（`Sdcb.LibRaw`，LibRaw 0.21.1） | CR3、ORF、RW2 等容器型 RAW |
| 3 | LibRaw 半尺寸传感器解码（相机白平衡、8-bit sRGB） | 没有内嵌预览的 RAW |
| 4 | 原始文件交给系统 WIC / 内置 libheif | JPEG、PNG、TIFF、BMP、GIF、WebP、HEIC/HEIF/AVIF |

| 格式 | 预览 | EXIF | 验证情况 |
| --- | --- | --- | --- |
| **Sony ARW（ILCE-7M5，14-bit，Lossless Compressed RAW 2）** | JpgFromRaw 全尺寸内嵌 JPEG | MetadataExtractor + Sony MakerNote | ✅ 真实样片端到端验证（7008×4672，快门/光圈/ISO/焦距/镜头/时间/位深/压缩类型） |
| Sony ARW（Compressed RAW 2，有损 ARW 6.0） | 同上（不依赖 LibRaw） | 同上 | 按同一路径设计，待实机确认 |
| Canon CR2 | TIFF JPEG Strip 全尺寸预览 + 方向纠正 | ✅ | 真实样片（EOS 7D，5184×3456，Orientation 6）验证 |
| DNG（iPhone） | TIFF JPEG Strip + 方向纠正 | ✅ | 真实样片验证 |
| Canon CR3 / Nikon NEF / Fujifilm RAF / ORF / RW2 / PEF 等 | 内嵌 JPEG → LibRaw | ✅（通用 EXIF） | 逻辑已测；除 CR2 外未逐一用真机样片验证，欢迎反馈 |
| JPEG / PNG / TIFF / BMP / GIF / WebP | WIC 原始解码 | ✅ | ✅ |
| HEIC / HEIF / AVIF | 内置 libheif（Windows）→ 回退 WIC | ✅ | EXIF 用真实 HEIC 验证；libheif 原生解码路径需在 Windows 上实测 |
| Sigma X3F | — | — | 暂不支持 |

> 欢迎把你手上其他品牌/机型的 RAW 问题反馈到 Issues（附上相机型号、文件后缀和现象即可）。

## 技术实现简述

本项目参考了 [hety0211/lumen-raw](https://github.com/hety0211/lumen-raw) 的 RAW 预览与元数据方案（**只读参考其实现思路，未 fork、未复制代码**），并把它适配到 QuickLook 的 .NET Framework 4.6.2 插件环境：

- **QuickLook 插件模型**：实现 `QuickLook.Common.Plugin.IViewer`（`Priority = 20`，高于内置 ImageViewer 的 `0`，低于 PluginInstaller 的 `int.MaxValue`）。`PluginManager` 会从 `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\` 递归加载 `QuickLook.Plugin.*.dll`；`.qlplugin` 安装包是一个 zip，根目录包含 `QuickLook.Plugin.Metadata.config`（`Namespace / Version / Description`）。UI 用纯 C# 代码构建 WPF 控件（不使用 XAML），因此可以在 macOS/Linux 上直接 `dotnet build` 交叉编译 net462 插件。
- **格式路由**（`PhotoFormats`）：扩展名白名单 + 无扩展名文件按魔数识别（JPEG/PNG/TIFF/HEIF/AVIF/CR3/RAF/ORF/RW2/WebP）。
- **RAW 内嵌 JPEG 直读**（`EmbeddedPreviewExtractor`）：遍历 TIFF IFD 链（支持大小端、ORF/RW2 魔数），收集 `JPEGInterchangeFormat/Length (0x0201/0x0202)` 与 JPEG 压缩的 Strip `(0x0111/0x0117)`，用 JPEG SOF 读出尺寸后取像素数最大的一张；Fujifilm RAF 读 84/88 字节处的偏移与长度。lumen-raw 在 LibRaw 无法打开文件（Sony *Compressed RAW 2*，ILCE-7M5）时调用 ExifTool 取内嵌 JPEG；这里改为纯托管解析，零外部依赖、速度更快（A7M5 的 41 MB ARW：内嵌 JPEG 提取约 4 ms，完整 EXIF 解析约 0.5 s，都在后台线程执行；QuickLook 的 `Prepare` 阶段只读尺寸头）。
- **方向合并规则**（`PreviewPipeline.ResolveEmbeddedOrientation`）：与 lumen-raw 的 `thumb_flip` / `already_upright` 等价——优先用内嵌 JPEG 自带的 Orientation；没有时用 RAW 的 Orientation，但若预览形状已经和竖直后的照片一致则不重复旋转。
- **LibRaw**（`Sdcb.LibRaw` 0.21.1.7 + `Sdcb.LibRaw.runtime.win64` 原生库）：插件启动后按需从插件目录 `libraw\` 预加载 `libraw.dll`（由 `raw_r.dll` 改名，匹配 P/Invoke 名）及其依赖 `jpeg8.dll`、`lcms2.dll`、`zlib1.dll`；依次尝试 `ExportThumbnail` 与半尺寸 `DcrawProcess`。
- **HEIF/AVIF**（`HeifDecoder`）：自写约 10 个 libheif C API 的 P/Invoke，调用 `libheif\libheif.dll`（来自 `FileOnQ.Imaging.Heif` 1.0.1 的原生 `heif.dll`，搭配 `libde265.dll` 与 `dav1d.dll`，合计约 2 MB），失败时由界面回退 WIC。
- **EXIF**（`ExifReader`）：[MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) 2.8.1 读取 EXIF / GPS / Sony MakerNote / HEIF 元数据；对常见枚举做了中文化（曝光程序、测光、闪光灯、白平衡等）；Sony 的 `SonyRawFileType`（SubIFD tag `0x7000`）映射为 `Sony Lossless Compressed RAW 2` 等文本；位深取 SubIFD `BitsPerSample`。
- **为什么不用 Magick.NET / LibHeifSharp**：QuickLook 的 ImageViewer 已依赖约 100 MB 的 Magick.NET，主要靠 ImageMagick 的 LibRaw 委托处理 RAW，对新机型支持取决于其内置 LibRaw 版本；本插件改用约 2 MB 的 libheif 原生组合与约 2 MB 的 LibRaw 动态库，安装包仅 3.8 MB，行为可预测。LibHeifSharp 是 LGPL 托管封装且版本较旧，直接 P/Invoke 更简单。

## 项目结构

```
quicklook-photo-exif-preview/
├── src/
│   ├── PhotoExifPreview.Core/              # 跨平台核心库（netstandard2.0 + net8.0）
│   │   ├── PhotoFormats.cs                 # 扩展名 / 魔数路由
│   │   ├── JpegProbe.cs                    # JPEG SOF 尺寸与 APP1 Orientation
│   │   ├── EmbeddedPreviewExtractor.cs     # TIFF IFD / RAF 内嵌 JPEG 提取
│   │   ├── LibRawDecoder.cs                # Sdcb.LibRaw 封装 + 原生库预加载
│   │   ├── HeifDecoder.cs                  # libheif P/Invoke
│   │   ├── ExifReader.cs / PhotoMetadata.cs
│   │   └── PreviewPipeline.cs              # 分层预览决策与方向合并
│   ├── QuickLook.Plugin.PhotoExifPreview/  # net462 WPF 插件（无 XAML）
│   │   ├── Plugin.cs                       # IViewer 实现
│   │   ├── PreviewSizing.cs                # 窗口自适应尺寸
│   │   └── PhotoPreviewPanel.cs            # 图片区 + EXIF 面板
│   └── PhotoExifPreview.Cli/               # 控制台验证工具（photoexif）
├── tests/PhotoExifPreview.Tests/           # xUnit 测试（65 项）
│   └── fixtures/                           # 合成的小 JPEG（无个人数据）
├── packaging/
│   ├── QuickLook.Plugin.Metadata.config    # .qlplugin 元数据
│   └── pack.sh                             # 构建并生成 .qlplugin / .zip
├── .github/workflows/build.yml             # Windows CI：测试 + 打包
├── THIRD-PARTY-NOTICES.md
└── README.md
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

# 4. 打包 .qlplugin（输出到 artifacts/）
./packaging/pack.sh
```

在 Windows 上运行 CLI 验证 LibRaw / libheif 路径时，可以把解压后的包目录中的原生库路径传给环境变量：
`PHOTOEXIF_LIBRAW_DIR=...\libraw`、`PHOTOEXIF_LIBHEIF_DIR=...\libheif`。

### 本地验证记录（macOS 交叉构建）

- `dotnet test`：**65 / 65 通过**（含合成 ARW/CR2/NEF/RAF TIFF、EXIF 解析、方向合并规则）。
- 真实样片 CLI 验证：
  - Sony A7M5 `A7V06409.ARW`（41 MB，14-bit，Sony Lossless Compressed RAW 2）→ `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸`，EXIF：`1/250 s · f/4 · ISO 100 · 200 mm · 0 EV · Sony ILCE-7M5 · FE 70-200mm F4 Macro G OSS II · 2026-11-29 16:48:57.865 (UTC+08:00)`；
  - Canon EOS 7D `IMG_0170.CR2` → `TIFF JPEG Strip · 5184 × 3456 · 全尺寸 · 应用方向 6`；
  - iPhone 17 Pro Max DNG → `TIFF JPEG Strip · 4032 × 3024 · 全尺寸 · 应用方向 6`；
  - 多张 A7M5 ARW / 机内 JPEG / HEIC（EXIF 读取）。
- **未在 macOS 上运行的部分**：WPF 插件界面与 Windows 原生库（LibRaw / libheif）需要在 Windows 上实测，见下方清单。

## Windows 实测清单（v1.0.0）

1. 双击 `QuickLook.Plugin.PhotoExifPreview-1.0.0.qlplugin` → QuickLook 弹出安装面板 → 安装 → 退出并重启 QuickLook。
2. 选中一张 A7M5 的 **ARW** 按空格：
   - 画面方向正确、满幅 3:2，无黑边、无裁切错位；
   - 左下角徽标显示 `相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2`；
   - 右侧面板出现快门 / 光圈 / ISO / 焦距 / 曝光补偿卡片，相机 `Sony ILCE-7M5`、镜头、拍摄时间；点击「全部 EXIF 标签」可展开完整列表。
3. 竖拍 ARW（如果相机方向传感器生效）：照片应竖直显示，不被二次旋转。
4. 机内设为「压缩 RAW」（有损，ARW 6.0）的 ARW：同样应显示全尺寸内嵌 JPEG 预览。
5. 按 `I` 键 / 点击右上角按钮切换信息面板；拖动窗口大小，图片应保持比例。
6. 预览 JPEG / HEIC / PNG / TIFF：图像正常、EXIF 面板正常；HEIC 即使没装 Store 扩展也应能显示（由内置 libheif 解码）。
7. 异常时请查看 QuickLook 日志 `%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log`，或把界面上的错误文字截图反馈。

## 已知限制

- 原生库（LibRaw / libheif）仅提供 **Windows x64** 版本；ARM64 或 x86 宿主会自动回退到内嵌 JPEG / WIC，此时 CR3 等依赖 LibRaw 的格式可能无法预览。
- WebP 依赖 Windows 自带的 WIC 解码器（Windows 11 通常已内置 WebP 图像扩展）。
- 动画 GIF 只显示第一帧。
- 仅用于预览显示：超大 JPEG 预览解码上限为 3840 px 长边（不影响 EXIF 读取，不做导出）。
- 界面文案目前为中文。
- Sigma X3F 暂不支持。

## 致谢与许可

- [lumen-raw](https://github.com/hety0211/lumen-raw) — RAW 预览分层策略、内嵌 JPEG 回退与方向合并规则的参考来源。
- [QL-Win/QuickLook](https://github.com/QL-Win/QuickLook) — 宿主程序与插件接口。
- [LibRaw](https://www.libraw.org/) / [Sdcb.LibRaw](https://github.com/sdcb/Sdcb.LibRaw)、[MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet)、[libheif](https://github.com/strukturag/libheif)。

本项目代码以 [MIT License](LICENSE) 发布；随包分发的第三方组件及其许可详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
