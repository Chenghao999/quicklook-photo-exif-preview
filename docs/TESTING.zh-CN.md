# 测试计划 · QuickLook Photo EXIF Preview

[English](TESTING.md) | **简体中文**

状态：v1.15.0（2026-12-23）。与[支持说明](SUPPORT.zh-CN.md)和[后续修改计划](ROADMAP.zh-CN.md)配套阅读。

## 1. 已经验证过的内容

| 方面 | 方式 | 结果 |
| --- | --- | --- |
| 核心逻辑 | `dotnet test`（xUnit，net8.0，可在 macOS/Linux/Windows 运行）共 317 项：格式路由与魔数识别、JPEG 头/方向探测、合成 ARW/CR2/NEF/RAF TIFF 与 CRX（CR3）结构、内嵌 JPEG 提取（含 Strip 偏移、大端、越界、IFD 环、CR3 PRVW 的 JPEG/HEVC/截断/多盒）、EXIF 解析（中英文标签/枚举、IFD0 中存储的镜头/序列号/枚举回退、镜头规格格式化、SubIFD RAW 位深）、方向合并规则、16-bit 线性 DNG（Strip、Predictor、缩放、ColorMatrix1、并行行解码）、CR3 HEVC 盒解析（PRVW/THMB、hvcC 数组、IMGD NAL 长度、colr nclx）、HEVC Y'CbCr → sRGB 与 PQ → SDR 转换（对照 lumen-raw 参考值）、界面语言检测（CurrentUICulture → InstalledUICulture → GetUserDefaultUILanguage，简体 / 繁体 / English）与简繁转换、预览缓存（内存 LRU、磁盘缓存往返/淘汰/损坏、BuildCached）、XMP 星级评分（附件、内嵌、优先级）、离线逆地理编码（合成数据集：25 km 规则、人口最多城市选择、同省/州最近本地地点作为区/街道、150 km 偏远地区回退、国家回退、海岸邻格、非法坐标、损坏数据；真实 GeoNames 查询：杭州 / 东京 / 旧金山 / 悉尼 / 纽约 / 黄石 / 海洋；中国大陆与港澳台中文地名及大陆官方命名；其他国家仅国家/省州汉化（如 日本 / 东京都、新西兰 / 奥克兰大区）且城市/区街道保留英文；直方图采样（RGB / 亮度分箱、BGR 支持、子采样预算）；GPS TIFF 样例经 ExifReader 在 zh / zh-TW / en 下的输出）、ICC 色彩管理（ICC v2/v4 矩阵/TRC 解析、sRGB 等效判定、Display P3 → sRGB 数值、内置 Adobe RGB (1998) 生成与转换、JPEG APP2 分段提取、HEIF colr prof/rICC 提取、管线中内嵌 ICC / EXIF Adobe RGB 回退 / 内嵌 ICC 优先）、LibRaw 202611 快照色彩转换（16-bit 线性相机 RGB → sRGB、行归一化不影响结果、中性灰保持中性、无效矩阵/奇异矩阵返回 null、扩展名候选 ARW/NEF/NRW）、多语言（`Translations.config` 与 QuickLook 相同的 29 个语言块、`LocKeys` 中每个键在所有 29 个语言块都存在且非空、zh-CN / zh-TW / en 源翻译、未知语言回退 en、父语言解析、注入本地化器、26 个非源语言块均已实际翻译（每块超过 200 个键与英文不同））、IPTC 字段（中英文）、GPS 拍摄方向/目标经纬度/目标方位/轨迹/速度、Sony Lens ID 映射表、HDR HEIC（Apple gain map 元数据解析、PQ/HLG → SDR 色调映射、非法输入、非 HDR 不变）、预览缓存 / 预取、任务取消、RAW 回退到 WIC、libheif 不可用回退 | ✅ 317 / 317 通过 |
| CI | GitHub Actions `.github/workflows/build.yml`（ubuntu-latest）：每次推送自动跑 `dotnet test` + `packaging/pack.sh` + 上传 `.qlplugin` 构建产物 | ✅ 通过（约 40 秒） |
| 真实样片 CLI（macOS 交叉构建的 net462 插件） | `PhotoExifPreview.Cli` 实测：Sony Alpha 7 V `A7V06409.ARW`（41 MB、14-bit、Lossless Compressed RAW 2 → JpgFromRaw 7008 × 4672 + 完整 EXIF）、多张 Alpha 7 V ARW、Canon `CR2`（5184 × 3456、应用方向 6）、iPhone DNG（4032 × 3024、应用方向 6）、机内 Alpha 7 V JPEG、HEIC（EXIF） | ✅ |
| 插件构建 | macOS 上 `dotnet build` 编译 net462 WPF 插件（`EnableWindowsTargeting`）；`pack.sh` 检查包结构（必要 DLL 齐全、不包含 `QuickLook.Common.dll`） | ✅ |
| 发布资产 | 从 GitHub 下载已发布的 `.qlplugin` 并与本地构建对比 SHA-256 | ✅ |

**尚未验证（需要 Windows）**：WPF 面板的渲染与交互、QuickLook.exe 加载插件、Windows 原生 DLL 路径（LibRaw 缩略图/传感器解码、libheif 的 HEIC/AVIF 解码）。下面是这部分测试计划。

## 2. 测试层级

| 层级 | 时机 | 执行者 | 工具 |
| --- | --- | --- | --- |
| **T0 — 自动化** | 每次提交 / PR | CI | `dotnet test`、`pack.sh` |
| **T1 — Windows 冒烟测试** | 每个版本发布前 | 维护者 | 手工清单（§3） |
| **T2 — Windows 格式矩阵** | 每个功能版本 / 有新样片时 | 维护者 + 贡献者 | 手工矩阵（§4） |
| **T3 — 原生路径验证** | 涉及原生 DLL 的版本 | 维护者 | 手工 + CLI（`PHOTOEXIF_LIBRAW_DIR` / `PHOTOEXIF_LIBHEIF_DIR`）（§5） |
| **T4 — 多语言检查** | 涉及界面文案的版本 | 维护者 | 手工（§6） |
| **T5 — 健壮性 / 回归** | 每个版本 | 维护者 | 手工（§7） |

## 3. T1 — Windows 冒烟测试

- **主题**：QuickLook 切到浅色 / 深色（或 Windows 应用浅色 / 深色模式）后重新预览：图片区、EXIF 面板、参数卡片、徽标与直方图使用对应的浅色（白底深字）或深色配色，文字对比清晰、无残留的深色/浅色块。
（第一优先级，必须通过）

环境：Windows 10/11 x64，已安装 QuickLook 4.6.0。准备一张 Sony Alpha 7 V 的无损压缩 ARW（可选：一张竖拍 ARW、一张有损压缩 RAW，再加一张 JPEG）。

1. **安装**：双击 `QuickLook.Plugin.PhotoExifPreview-1.15.0.qlplugin` → QuickLook 安装面板 → 安装 → 托盘图标右键 Quit → 重新启动 QuickLook。预期：没有「插件加载失败」弹窗。
2. **Alpha 7 V ARW**：资源管理器选中后按空格。预期：
   - 满幅 3:2、方向正确、无黑边、无裁切错位；
   - 左下角徽标：`相机内嵌 JPEG · JpgFromRaw · 7008 × 4672 · 全尺寸 · 14-bit · Sony Lossless Compressed RAW 2`（英文界面：`Camera embedded JPEG · JpgFromRaw · 7008 × 4672 · full size · 14-bit · Sony Lossless Compressed RAW 2`）；
   - 右侧面板卡片：`快门 1/250 s`、`光圈 f/4`、`ISO 100`、`焦距 200 mm`、`曝光补偿 0 EV`；
   - 相机 `Sony ILCE-7M5`、镜头 `FE 70-200mm F4 Macro G OSS II`、时间 `2026-11-29 16:48:57.865 (UTC+08:00)`；
   - **全部 EXIF 标签 (N)** 能展开完整列表，不卡顿。
   - **位置**（带 GPS 的照片）：在经纬度、海拔上方显示英文的 `国家 / 省/州 / 城市 / 区 / 街道`（如 `China / Zhejiang / Hangzhou / Mishixiang`）；中文界面下中国大陆显示官方全称中文（`中国 / 浙江省 / 杭州市 / 米市巷街道`，洛阳市 → `中国 / 河南省 / 洛阳市 / 洛龙区`，瀍河回族区保留民族自治全称），港澳台显示 `中国 / 香港特别行政区 / 香港 / 旺角`、`中国 / 澳门特别行政区 / 澳门 / 大堂区`、`中国 / 台湾省 / 台北 / 内湖`；QuickLook 本次启动后第一张 GPS 照片会稍慢一点（加载内嵌数据集）。
3. **竖拍 ARW**：方向正确、不被二次旋转；窗口高于宽。
4. **有损压缩 RAW 的 ARW**：仍显示全尺寸内嵌 JPEG（徽标文案相同）。
5. **面板开关**：点击右上角按钮；在窗口内点一下后按 `I`；两者都能切换面板。按 `R` / `Shift+R` / 点击「旋转 (R)」旋转预览（显示角度徽标，`Ctrl+R` 重置，缩放 / 平移仍正常，不修改文件）。
6. **直方图**：按 `H` 或点击右上角「直方图 (H)」在右侧面板机型与镜头下方显示 / 隐藏直方图；点击直方图右上角按钮在「RGB 三色」/「纯白」之间切换；切换照片时保持显示，状态与色彩模式重启 QuickLook 后保持。
6. **调整窗口大小**：图片保持比例，面板不被裁切。
7. **窗口行为**：标题栏显示文件名；空格/Esc 仍可关闭窗口；快速切换文件时旧预览不会串到新预览，也不抛异常。
8. **日志检查**：`%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log` 没有新增异常。

## 4. T2 — Windows 格式矩阵

每一行：用空格打开文件；记录通过/失败、徽标文案、EXIF 面板是否有数据，异常时截图。标 ⬜ 的样片还需要向社区征集。

### 4.1 标准图片

| 文件 | 预期预览 | 预期 EXIF | 状态 |
| --- | --- | --- | --- |
| JPEG（Alpha 7 V） | WIC 原始解码，方向正确 | 参数卡片 + 相机 + 镜头 | ⬜ Windows |
| JPEG（竖拍，方向 6/8） | 自动旋转 | 应用方向 | ⬜ Windows |
| PNG（无 EXIF） | WIC | 仅尺寸，无参数卡片 | ⬜ Windows |
| TIFF 8-bit / 16-bit | WIC | 尺寸 | ⬜ Windows |
| BMP、GIF（第一帧） | WIC | 尺寸 | ⬜ Windows |
| WebP | WIC（WebP 扩展） | 尺寸 / EXIF | ⬜ Windows |
| HEIC（iPhone 或相机，含 EXIF） | libheif 解码（徽标 `libheif 解码`），失败回退 WIC | 参数卡片 + 相机 + 镜头 | ⬜ Windows |
| 没有安装 HEIF/HEVC 商店扩展的系统上的 HEIC | 必须仍能通过内置 libheif 解码 | 同上 | ⬜ Windows |
| AVIF | libheif + dav1d | 尺寸 | ⬜ Windows |

### 4.2 相机 RAW

| 品牌 / 样片 | 文件 | 预期预览来源 | 状态 |
| --- | --- | --- | --- |
| Sony Alpha 7 V ARW（横拍、竖拍、有损） | 自己的文件 | 内嵌 JPEG `JpgFromRaw` | ⬜ Windows（CLI ✅） |
| Sony 其他机身 ARW（如 A7 III / A7R V…） | 待征集 | 内嵌 JPEG 或 LibRaw | ⬜ 需要样片 |
| Canon CR2 | `IMG_0170.CR2` | TIFF JPEG Strip + 方向 6 | ⬜ Windows（CLI ✅） |
| Canon CR3（R / R5 / R6…） | 待征集 | LibRaw 缩略图（或半尺寸解码） | ⬜ 需要样片 |
| Canon CR3 HDR-PQ（R5 Mark II HDR 模式） | 待征集 | `CR3 HEVC 预览 · HDR PQ → SDR · libde265 解码`（解析 PRVW/THMB HEVC 盒，PQ 映射到 SDR）；失败回退 LibRaw/WIC | ⬜ 需要样片 |
| Nikon NEF（含 Z 8/Z 9/Z 50 II/Z 5 II 高效率） | 待征集 | 内嵌 JPEG | ⬜ 需要样片 |
| Nikon NRW | 待征集 | 内嵌 JPEG / LibRaw | ⬜ 需要样片 |
| Fujifilm RAF（X-Trans） | 待征集 | RAF 内嵌 JPEG | ⬜ 需要样片 |
| Panasonic RW2 / RAW | 待征集 | LibRaw 缩略图 | ⬜ 需要样片 |
| Olympus / OM System ORF | 待征集 | LibRaw 缩略图 | ⬜ 需要样片 |
| Pentax PEF、Samsung SRW | 待征集 | 内嵌 JPEG / LibRaw | ⬜ 需要样片 |
| Leica RWL / DNG | 待征集 | DNG 路径 | ⬜ 需要样片 |
| Hasselblad 3FR / FFF | 待征集 | 内嵌 JPEG / LibRaw | ⬜ 需要样片 |
| Phase One IIQ、Leaf MOS、Mamiya MEF | 待征集 | 内嵌 JPEG / LibRaw | ⬜ 需要样片 |
| Epson ERF、Minolta MRW、Kodak DCR / KDC | 待征集 | 内嵌 JPEG / LibRaw | ⬜ 需要样片 |
| DNG（iPhone、Adobe、相机） | 自己的样片 | 内嵌 JPEG + 方向 6 | ⬜ Windows（CLI ✅） |
| DNG 16-bit 线性 RGB（LUMEN RAW 导出） | 用 LUMEN RAW 导出一张 | `16-bit 线性 DNG`，线性 → sRGB | ⬜ Windows（单元测试 ✅） |

## 5. T3 — Windows 原生路径验证

| 路径 | 如何触发 | 预期 |
| --- | --- | --- |
| LibRaw 缩略图 | 没有标准 TIFF 预览的 RAW（如 CR3、ORF、RW2） | 徽标 `LibRaw 缩略图`；失败时面板提示并尝试 WIC |
| LibRaw 半尺寸传感器解码 | 没有内嵌预览的 RAW | 徽标 `LibRaw 传感器解码 · 半尺寸` |
| libheif 解码 | 没装商店 HEIF 扩展的机器上打开 HEIC/AVIF | 徽标 `libheif 解码` |
| libde265 HEVC（CR3 HDR-PQ） | 以 HDR PQ 拍摄的 CR3（如 EOS R5 Mark II HDR 模式） | 徽标 `CR3 HEVC 预览 · … · HDR PQ → SDR · libde265 解码`；颜色接近相机 SDR 渲染（无偏粉/偏绿）；工作线程解码无报错（日志无 libde265 警告） |
| 缺少 VC++ 运行库 | （没有 VC++ 2015–2022 x64 的虚拟机） | Alpha 7 V ARW 仍可预览（内嵌 JPEG）；LibRaw/libheif 给出明确错误 |
| Windows 上跑 CLI | `PHOTOEXIF_LIBRAW_DIR=<插件目录>\libraw PHOTOEXIF_LIBHEIF_DIR=<插件目录>\libheif dotnet run --project src/PhotoExifPreview.Cli -c Release -- sample.cr3 --lang en` | 报告 `Source: LibRaw thumbnail/sensor decode`、`libheif decode`，HDR-PQ CR3 则为 `CR3 HEVC preview` |

## 6. T4 — 多语言检查

1. Windows 显示语言 = 中文（简体）：面板标题为 `拍摄参数 / 器材 / 图像与文件 / 时间 / 位置 / 作者与版权`，卡片为 `快门 / 光圈 / ISO / 焦距 / 曝光补偿`，按钮 `隐藏信息 (I)`，枚举值为中文。
2. 显示语言 = 中文（繁體）（zh-TW / zh-HK）：面板标题为 `拍攝參數 / 器材 / 影像與檔案 / 時間 / 位置 / 作者與版權`，卡片为 `快門 / 光圈 / ISO / 焦距 / 曝光補償`，按钮 `隱藏資訊 (I)`，枚举值如 `手動 (M)`、`多重測光（評價測光）`、`關閉（未閃光）`。中文 Windows 上即使宿主线程的 `CurrentUICulture` 为英文，面板也必须保持中文（`InstalledUICulture` / `GetUserDefaultUILanguage()` 回退）。
3. 显示语言 = English：`Shooting / Gear / Image & file / Time / Location / Author & copyright`，卡片 `Shutter / Aperture / ISO / Focal length / Exposure comp.`，按钮 `Hide info (I)`，枚举值如 `Manual (M)`、`Multi-segment / evaluative`、`Off, did not fire`。
4. 其他显示语言（如 日本語、Deutsch）：插件随包 `Translations.config` 已包含全部 29 个语言块（与 QuickLook 宿主一致），通过 `QuickLook.Common.Helpers.TranslationHelper` 读取；未知语言/缺失键按「精确语言 → 父语言 → `en` → 键名」回退。当前 日本語 / Deutsch 等 26 个语言块为完整机器翻译（第一版，欢迎母语者修正），界面应显示对应语言且不报错；`TranslationsConfigTests` 保证 29 个语言块键齐全且确实已翻译。
5. CLI：`--lang zh`、`--lang zh-tw`（或 `zh-Hant`）、`--lang en` 输出对应语言的标签；任意其他区域名（如 `--lang ja`、`--lang de`）通过同一份 `Translations.config` 解析（未翻译时回退英文）。

## 7. T5 — 健壮性与回归

- 空文件 / 截断文件 / 改了扩展名的文本文件（文本改名为 `foo.arw`）→ 错误面板显示可读提示，不崩溃。
- 文件被其他程序占用或正在复制 → 仍可打开或显示错误，不崩溃。
- 含中文、空格、`#`、`%` 的路径 → 正常打开。
- 混合 RAW/JPG/PNG/TIFF/HEIC 的文件夹 → 用方向键/空格快速切换，每次干净切换。
- 面板滚轮滚动；「全部 EXIF 标签」列表可在面板内滚动。
- 内存：连续打开 20 张 33 MP ARW，QuickLook 仍响应流畅（无位图泄漏导致的持续增长）。
- 性能 / 多核：解码 33 MP ARW 或大尺寸线性 DNG 时窗口仍在重绘（位图解码不在 UI 线程）；任务管理器能看到大型线性 DNG 与 CR3 HEVC 的短暂多核占用；按住空格快速切换 10+ 个文件后没有卡住的忙碌指示、没有串图，CPU 随后回到空闲。
- 以上操作后 QuickLook 日志无新增异常。

## 8. 缺陷反馈模板

```
- Windows 版本 / QuickLook 版本：
- 文件：相机型号、扩展名、大致大小（请勿公开上传个人照片；描述或 CC0/合成样片即可）：
- 预期 vs 实际（徽标文案、面板内容、截图）：
- %AppData%\pooi.moe\QuickLook\QuickLook.Exception.log 的日志尾部：
- 显示语言：
```

## 9. 样片征集计划（社区）

最优先需要：**Canon CR3（含 R5 Mark II HDR）、Nikon NEF（含高效率）、Fujifilm RAF、Olympus ORF、Panasonic RW2、Pentax PEF、Samsung SRW、Leica RWL、Hasselblad 3FR/FFF、Phase One IIQ、Leaf MOS、Mamiya MEF、Epson ERF、Minolta MRW、Kodak DCR/KDC**，以及竖拍 ARW。每份样片先用 CLI（`--out-dir`）验证，再在 Windows 上验证；某个品牌通过后，在[支持说明](SUPPORT.zh-CN.md)中把该行标为已验证。

仓库的「样片提交 / 问题反馈」Issue 模板已列入修改计划。

## 10. 发布回归清单

1. `dotnet test` 全部通过。
2. `PHOTOEXIF_TEST_ARW=<真实 Alpha 7 V ARW> dotnet test --filter RealSonyA7M5Arw_WhenProvidedViaEnvironment` 通过。
3. CLI 抽查：Alpha 7 V ARW、CR2、DNG、JPEG、HEIC、线性 DNG，`--lang zh` 与 `--lang en`。
4. 版本号在 `packaging/QuickLook.Plugin.Metadata.config` 与两个 `.csproj` 中同步；README 资产名同步。
5. `./packaging/pack.sh`；在 Windows 上安装 `.qlplugin` 并重跑 T1。
6. 发布 GitHub Release（`.qlplugin` + `.zip`）；下载资产核对 SHA-256 与本地一致。
7. 若状态有变化，更新[支持说明](SUPPORT.zh-CN.md) / 本测试计划。
