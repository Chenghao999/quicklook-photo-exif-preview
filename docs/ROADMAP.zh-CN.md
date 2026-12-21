# 后续修改计划

[English](ROADMAP.md) | **简体中文**

状态：v1.2.0（2026-12-20）。与[支持说明](SUPPORT.zh-CN.md)、[测试计划](TESTING.zh-CN.md)配套阅读。
优先级：**P0** = 阻碍可信发布；**P1** = 下一个功能版本；**P2** = 有空再做。⬜ 未开始，✅ 已完成。

## P0 — Windows 验证与修复

- ⬜ 在 Windows 10/11 x64 + QuickLook 4.6.0 上安装 v1.2.0 `.qlplugin`，完整跑一遍 T1 冒烟清单（[测试计划 §3](TESTING.zh-CN.md#3-t1--windows-冒烟测试第一优先级必须通过)）。
- ⬜ 验证 WPF 面板渲染（字体、深色配色、滚动、切换按钮、`I` 快捷键），修复与设计不符的地方——目前界面只在 macOS 上编译检查过。
- ⬜ 验证 Windows 原生 DLL 路径：LibRaw 缩略图/半尺寸解码（CR3/ORF/RW2 样片）、libheif 的 HEIC/AVIF 解码与 libde265 的 CR3 HEVC 解码；确认缺少 VC++ 2015–2022 x64 运行库时的提示信息。
- ⬜ 截取真实 Windows 截图（中文 + 英文界面、A7M5 ARW + EXIF 面板）补充到两个 README。

### Windows 实机测试发现（2026-12-21，v1.2.0）

- ✅ Sony A7 V（ILCE-7M5）ARW、iPhone 17 Pro Max HEIC、Nikon Z5 NEF 在 Windows 上预览与 EXIF 面板均正常。
- ⬜ **修复：Canon CR2 在 Windows 上预览很暗。** 问题出现在 2016 年文件夹里的 Canon EOS 7D CR2（如 `2016_02_15/IMG_0069.CR2`；该文件夹 162 个 CR2 结构相同）。在 macOS 上提取器与 CLI 选中的是明亮的 IFD0 全尺寸预览（`TIFF JPEG Strip`，5184 × 3456，2,590,969 字节，平均亮度 ≈ 139/255，与同目录 `.JPG` 一致；IFD1 是 160 × 120 缩略图，IFD3 是 1340 × 3516 的 SOF3 RAW 切片，面积都更小），所以 Windows 上实际走的是另一条路径。下一步：在 Windows 上看左下角来源徽标（正常应为 `相机内嵌 JPEG · TIFF JPEG Strip · 5184 × 3456 · 全尺寸`；若显示 `LibRaw …` 或 `系统 WIC / RAW 扩展（回退）` 说明内嵌 JPEG 路径没命中），并确认同目录 `.JPG` 是否正常，然后修掉 Windows 专属路径，并用真实 CR2 样片补回归测试。
- ⬜ **修复：中文 Windows + 中文 QuickLook 下插件界面显示英文。** `UiText.DetectLanguage()` 只检查 `CultureInfo.CurrentUICulture`（与 QuickLook 自身 `TranslationHelper` 读的是同一个值；v1.0.0 是纯中文，v1.1.0 起按 CurrentUICulture 切换）。加固语言检测：保留 CurrentUICulture 优先，再依次回退到 `CultureInfo.InstalledUICulture` 和 Win32 `GetUserDefaultUILanguage()` / `GetUserDefaultLocaleName()`（主语言 0x04 = 中文），保证中文显示语言一定出现中文；给回退链补单元测试。

## P1 — 多语言支持与 QuickLook 自身的多语言机制对齐

**现状（v1.2.0）**：插件按 `CultureInfo.CurrentUICulture` 选择语言，用 `Localized.Pick(language, zh, en)` 在两组硬编码字符串间切换；只有 `简体中文` 与 `English` 两种；标签与 EXIF 枚举文本分散在 `ExifReader.cs`、`PreviewPipeline.cs`、`LibRawDecoder.cs`、`HeifDecoder.cs`、`PhotoPreviewPanel.cs`、`UiText.cs`。

**目标：沿用 QuickLook 自身的本地化机制：**

1. **随包提供插件版 `Translations.config`**（与宿主仓库 `QuickLook/Translations.config` 同一套 XML 结构）：
   ```xml
   <Translations>
     <en>
       <Section_Shooting>Shooting</Section_Shooting>
       ...
     </en>
     <zh-CN>
       <Section_Shooting>拍摄参数</Section_Shooting>
       ...
     </zh-CN>
     ...
   </Translations>
   ```
   放在 `.qlplugin` 包内插件 DLL 同级目录，并加入 `pack.sh` 的必备文件检查。
2. **通过 `QuickLook.Common.Helpers.TranslationHelper.Get(id, file, locale, failsafe)` 读取**，显式传入插件自己的 `Translations.config` 路径（默认 `domain` 查找假设插件装在 QuickLook 程序目录下，而用户插件实际位于 `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin\...`）。这样回退顺序与 QuickLook 完全一致：精确语言 → 父语言 → `en` → failsafe。
3. **覆盖 QuickLook 宿主 `Translations.config` 的全部 29 个语言代码**（`ar, ca, de, el, en, es, fr, he, hi, hu-HU, id-ID, it, ja, ko, mr, nb-NO, nl-NL, pl, pt-BR, pt-PT, ro, ru-RU, sk, sv, tr-TR, uk-UA, vi, zh-CN, zh-TW`）。第一版可以是完整的机器翻译并以 `en` 兜底，欢迎母语者修正；`zh-CN` 与 `en` 作为长期维护的源语言。
4. **Core 去语言化**：把 `ExifReader`、`PreviewPipeline`、`LibRawDecoder`、`HeifDecoder` 里的 `UiLanguage` + `Localized.Pick(zh, en)` 换成注入的 `Func<string, string> localize`（字符串 ID → 文本）；CLI 保留内置的 `zh`/`en` 小表（或加载同一份 XML）。
5. **防漏保护**：增加单元测试解析插件 `Translations.config`，断言每个 key 在所有语言块中都存在且没有空块（对应 QuickLook 仓库「插件必须提供全部语言文件」的要求）；再测试未知语言时 `TranslationHelper.Get` 回退到 `en`。
6. **回归**：[测试计划](TESTING.zh-CN.md) T4，用 简体中文、English、日本語、Deutsch 四种显示语言验证。
7. **同步更新上游 PR #2122 的描述**（界面语言一行），保持与发布包一致。

## P1 — Canon CR3 HDR-PQ HEVC 预览（与 lumen-raw 对齐）— v1.2.0 已实现

lumen-raw 对 HDR PQ 拍摄的 CR3（如 EOS R5 Mark II）用 FFmpeg 解码内嵌 HEVC 预览并做 BT.2020 PQ → SDR 映射。

- ✅ `Cr3HevcParser`：在前 4 MiB 中查找带 `hvcC` 负载的 `PRVW` / `THMB` 盒；读取 `hvcC` 参数集数组、`IMGD` 图像 NAL 单元（1–4 字节 NAL 长度、可选前置长度）和 `colr` nclx 色彩信息。单元测试覆盖 PRVW、THMB、2 字节长度、全范围 colr 与 JPEG 预览 CR3。
- ✅ 通过随包的 `libde265.dll`（1.0.8）解码：`de265_start_worker_threads` 最多 4 个工作线程，工作线程未产出图像时单线程重试；支持 8/10-bit 平面、4:2:0 / 4:2:2 / 4:4:4。
- ✅ `HevcColorConverter` 做 Y'CbCr → sRGB：BT.2020/709/601 矩阵与范围，BT.2020 **PQ → SDR** 色调映射采用 lumen-raw 的公式（203 nit 参考白、高光滚降、BT.2020→BT.709 原色矩阵）。单元测试用 lumen-raw 数学推导的参考值比对 9 组 PQ 与 SDR 用例。
- ✅ 管线：带 HEVC 预览的 `.cr3` 跳过 LibRaw，应用 RAW 方向，徽标显示 `CR3 HEVC 预览 · 1620 × 1080 · HDR PQ → SDR · libde265 解码`。
- ⬜ 在 Windows 上用真实 HDR-PQ CR3 样片（如 EOS R5 Mark II HDR 模式）验证：方向、颜色（无偏粉/偏绿）、性能与工作线程稳定性；通过后在支持说明里把 Canon CR3 行标为已验证。
- ⬜ 如果真实样片出现 4:2:2 / 4:4:4 或不同的 `colr` 布局，再调整解析器/转换器（libde265 最高支持 10-bit）。

## P1 — 多核调度与大图性能 — v1.2.0 已实现

目标：解码 33–61 MP 照片、大尺寸线性 DNG 或 HEVC CR3 预览时，窗口不能卡死，也不能独占 CPU。

- ✅ CR3 HEVC 使用 libde265 工作线程（`min(ProcessorCount − 1, 4)` 个，失败时单线程重试）。
- ✅ `LinearDngReader`：预览像素 ≥ 200 000 时，输出行按 `min(ProcessorCount, outHeight / 64)` 分给多个工作线程，各自独立的 FileStream 与 Strip 缓存，写入互不重叠的行；并行行解码由现有的缩放 / Strip / ColorMatrix1 测试覆盖。
- ✅ WPF 位图解码移出 UI 线程：`PhotoPreviewPanel.RenderBitmap`（BitmapImage / BitmapDecoder / TransformedBitmap，全部冻结）在插件的后台 Task 中运行；UI 线程只赋值 `Image.Source`。
- ✅ 长边超过 3840 px 的 WIC 原图直接解码到 3840 px（BitmapImage 的 `DecodePixelWidth/Height`，对不接受该选项的解码器回退到 BitmapDecoder）。
- ✅ 取消：`PreviewPipeline.Build(path, language, CancellationToken)` 在解码阶段之间检查令牌；QuickLook 快速切换文件时会取消过期任务，插件在触碰 UI 前丢弃过期结果。取消逻辑有单元测试。
- ⬜ 在 Windows 上实测：33 MP A7M5 ARW、61 MP ARW、200 MP 线性 DNG、CR3 HEVC 的总耗时、CPU 与内存；据此调整线程数（例如 `de265_set_limit_TID`，低核心笔记本上减少线性 DNG 线程）。
- ⬜ 在真实 QuickLook WPF 宿主中验证后台冻结位图路径（无跨线程异常），并确认大图解码期间窗口仍可交互。
- ⬜ 考虑按当前显示器分辨率 / DPI 决定预览长边，而不是固定 3840 px。

## P1 / P2 — 格式与元数据深度

- ⬜ 征集未验证品牌的真实样片（Nikon NEF 含高效率、Fujifilm RAF、Olympus ORF、Panasonic RW2、Pentax PEF、Samsung SRW、Leica RWL、Hasselblad 3FR/FFF、Phase One IIQ、Leaf MOS、Mamiya MEF、Epson ERF、Minolta MRW、Kodak DCR/KDC、Canon CR3），修复样片暴露的问题；在[支持说明](SUPPORT.zh-CN.md)里逐行标为已验证。
- ⬜ 用样片确认 Phase One / Leaf 预览方向处理（lumen-raw 2.3.3 用同一套 `thumb_flip` 逻辑修复，本插件已实现该逻辑）。
- ⬜ 标准图片的内嵌 ICC 配置文件色彩管理（Display P3、Adobe RGB）以及 EXIF 标记为 Adobe RGB 的相机 JPEG——lumen-raw 会转换到显示色彩空间。
- ⬜ 更多元数据：Sony 数字 `LensID` → 镜头名映射表、XMP / IPTC、GPS 目标/方向字段。
- ⬜ HEIC/AVIF：用真实手机样片验证 10-bit 与 grid 图；确认 libheif 的 irot/imir 变换。
- ⬜ GoPro GPR / Sigma X3F / ARRI RAW 在没有可靠解码方案前保持不支持（与 lumen-raw 相同）。

## P2 — 工程与社区

- ⬜ 每个 Release 增加 `SHA256SUMS.txt` 资产（并在说明里列校验和），与 lumen-raw 一致。
- ⬜ 自动化发布步骤（同步 `QuickLook.Plugin.Metadata.config` 与两个 `.csproj` 版本号、README 资产名、`pack.sh`、`gh release create`、上传资产）。
- ⬜ CI 增加 Windows 任务（`windows-latest`：测试 + `pack.sh`），与 ubuntu 并行。
- ⬜ 增加 `.github/ISSUE_TEMPLATE`：问题反馈与样片提交模板（字段取自测试计划 §8）。
- ⬜ 精简安装包：审查复制进包的约 80 个 `netstandard` facade DLL，只保留 .NET Framework 4.6.2 真正需要的。
- ⬜ 展开「全部 EXIF 标签」时再懒加载列表（目前构建面板时就提前创建）。
- ✅ 上游列表：README 插件目录链接 PR [QL-Win/QuickLook#2120](https://github.com/QL-Win/QuickLook/pull/2120) 已合并（2026-12-20）；PhotoExifPreview 已加入 wiki [Available Plugins](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins)（2026-12-21，wiki 提交 `7072c4f`）；PR [#2122](https://github.com/QL-Win/QuickLook/pull/2122) 与 Issue [#2123](https://github.com/QL-Win/QuickLook/issues/2123) 因插件列表不在主仓库维护已被维护者关闭。
- ⬜ Windows 测试完成后给两个 README 加截图和简短演示 GIF。

## 非目标

- 编辑、显影、导出、批量转换——本插件只做 Quick Look 预览 + EXIF 查看。
- 替代 QuickLook 自带插件处理非照片格式。
