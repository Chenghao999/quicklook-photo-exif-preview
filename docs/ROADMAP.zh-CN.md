# 后续修改计划

[English](ROADMAP.md) | **简体中文**

状态：v1.1.1（2026-12-20）。与[支持说明](SUPPORT.zh-CN.md)、[测试计划](TESTING.zh-CN.md)配套阅读。
优先级：**P0** = 阻碍可信发布；**P1** = 下一个功能版本；**P2** = 有空再做。⬜ 未开始，✅ 已完成。

## P0 — Windows 验证与修复

- ⬜ 在 Windows 10/11 x64 + QuickLook 4.6.0 上安装 v1.1.1 `.qlplugin`，完整跑一遍 T1 冒烟清单（[测试计划 §3](TESTING.zh-CN.md#3-t1--windows-冒烟测试第一优先级必须通过)）。
- ⬜ 验证 WPF 面板渲染（字体、深色配色、滚动、切换按钮、`I` 快捷键），修复与设计不符的地方——目前界面只在 macOS 上编译检查过。
- ⬜ 验证 Windows 原生 DLL 路径：LibRaw 缩略图/半尺寸解码（CR3/ORF/RW2 样片）和 libheif 的 HEIC/AVIF 解码；确认缺少 VC++ 2015–2022 x64 运行库时的提示信息。
- ⬜ 截取真实 Windows 截图（中文 + 英文界面、A7M5 ARW + EXIF 面板）补充到两个 README。

## P1 — 多语言支持与 QuickLook 自身的多语言机制对齐

**现状（v1.1.1）**：插件按 `CultureInfo.CurrentUICulture` 选择语言，用 `Localized.Pick(language, zh, en)` 在两组硬编码字符串间切换；只有 `简体中文` 与 `English` 两种；标签与 EXIF 枚举文本分散在 `ExifReader.cs`、`PreviewPipeline.cs`、`LibRawDecoder.cs`、`HeifDecoder.cs`、`PhotoPreviewPanel.cs`、`UiText.cs`。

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

## P1 — Canon CR3 HDR-PQ HEVC 预览（与 lumen-raw 对齐）

lumen-raw 对 HDR PQ 拍摄的 CR3（如 EOS R5 Mark II）用 FFmpeg 解码内嵌 HEVC 预览并做 BT.2020 PQ → SDR 映射。本插件计划：⬜ 解析 CR3 的 `PRVW` / `THMB` 盒取 HEVC 负载；⬜ 用已随包提供的 `libde265.dll`（或系统已装 HEVC 扩展时的 Windows Media Foundation）解码；⬜ 按 lumen-raw `previews.py` 做 PQ → SDR 色调映射；⬜ 用一张 R5 Mark II HDR CR3 做样本测试，并为盒解析器加单元测试。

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
- ⬜ 性能：展开「全部 EXIF 标签」时再懒加载列表（目前是提前创建）；原生加载器保持首次使用时才初始化。
- ⬜ 上游列表：跟进 PR [QL-Win/QuickLook#2122](https://github.com/QL-Win/QuickLook/pull/2122)（文档插件画廊）与 Issue [#2123](https://github.com/QL-Win/QuickLook/issues/2123)（wiki Available Plugins）；更早的 README PR [#2120](https://github.com/QL-Win/QuickLook/pull/2120) 仍在 OPEN。
- ⬜ Windows 测试完成后给两个 README 加截图和简短演示 GIF。

## 非目标

- 编辑、显影、导出、批量转换——本插件只做 Quick Look 预览 + EXIF 查看。
- 替代 QuickLook 自带插件处理非照片格式。
