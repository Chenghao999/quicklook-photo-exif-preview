# 参与贡献 · QuickLook Photo EXIF Preview

[English](CONTRIBUTING.md) | **简体中文**

感谢你愿意一起来完善 QuickLook Photo EXIF Preview！欢迎反馈问题、提供照片样片、提出建议，也欢迎提交代码、翻译和文档修改。本说明介绍如何参与贡献，以及一项修改要满足哪些条件才能被合并。

---

## 参与方式

| 我想…… | 从这里开始 |
| --- | --- |
| 反馈问题 | [问题反馈模板](https://github.com/Chenghao999/quicklook-photo-exif-preview/issues/new?template=bug_report.yml) |
| 提供照片 / RAW 样片 | [样片提供模板](https://github.com/Chenghao999/quicklook-photo-exif-preview/issues/new?template=sample_submission.yml) |
| 提出功能或改进建议 | 先看[后续修改计划](docs/ROADMAP.zh-CN.md)和已有 issue，再开新 issue |
| 提交代码、翻译或文档 | 先阅读下方[修改条件](#修改条件)，再提交 Pull Request |

### 反馈问题

1. 先看[支持说明](docs/SUPPORT.zh-CN.md)——里面列出了已知限制和格式支持矩阵。
2. 使用问题反馈模板，并写明：
   - 插件版本、QuickLook 版本和 Windows 版本（例如 Windows 11 24H2 x64）；
   - 照片格式与文件的产生方式（相机型号、RAW 压缩模式、导出软件）；
   - 期望看到的结果与实际结果，界面异常请附截图；
   - 预览失败时请附上 `%AppData%\pooi.moe\QuickLook\QuickLook.Exception.log`。
3. **每个问题单独开一个 issue**，方便分别跟进和验证。

### 提供照片样片

样片是验证各品牌格式和机型专属 EXIF 的主要途径（需要哪些样片见[测试计划](docs/TESTING.zh-CN.md)）。

- **只提供你自己拍摄、且有权公开发布的照片。** 请使用样片提供模板。
- 公开发布前请先移除 GPS 位置、相机所有者姓名、序列号或人脸等信息，或者私下发给维护者；一句话描述拍摄地点就够了。
- 尽量使用下载链接或 GitHub 附件。**不要把样片、RAW 文件或个人数据提交进仓库**；`docs/*.local.md` 不要入库（已在 `.gitignore` 中忽略）。
- 样片只用于本插件的构建和测试。

### 提出修改建议

除了很小的修复之外（新增格式、新增依赖、界面改动、行为变化等），请先开 issue 并等维护者确认后再动手。动手前先看看[后续修改计划](docs/ROADMAP.zh-CN.md)和已关闭的 issue 里已经定下的决定——没有新的依据请不要重新讨论已经确定的方案。

---

## 修改条件

每个 Pull Request 都需要满足以下条件。

### 1. 许可

- 本项目以 **GNU GPL v3.0** 发布（见 [LICENSE](LICENSE)）。提交贡献即表示你同意该贡献同样以 GPL-3.0 授权。
- 只提交你自己编写的代码与资源，或来自与 GPL-3.0 兼容许可的来源；不要复制许可不兼容项目的代码。
- 新增的第三方组件或数据集必须与 GPL-3.0 兼容，并在 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) 中补充其许可与来源。
- 不要删除或改动许可文件、版权声明和第三方组件说明。

### 2. 范围与设计

- **一个 Pull Request 只做一件事。** 保持改动聚焦，不要把无关的重构和功能、修复混在一起。
- **完全离线。** 插件不得加入任何网络请求、遥测或在线查询。
- **不破坏原文件。** 预览不修改照片；星级评分写入照片旁的 `.xmp` 附件，预览旋转、缩放和 EXIF 读取都在内存中完成，绝不修改原始照片文件。
- **跨平台构建。** `PhotoExifPreview.Core` 目标框架为 `netstandard2.0` 与 `net8.0`；`QuickLook.Plugin.PhotoExifPreview` 为 `net462` WPF 插件、**不使用 XAML**（界面用 C# 编写，才能在 macOS / Linux 上交叉编译）。改动须保持能用 .NET 8 SDK 在 macOS、Linux、Windows 上构建。
- 不要随意修改 `global.json` 固定的 SDK 版本（固定为 SDK 8 是为了避免 Windows CI 把嵌入资源拆到单独的 assembly）。
- 没有事先在 issue 里讨论过的，不要新增 NuGet 依赖。
- 不要阻塞 UI 线程：解码、EXIF 解析和地名查询保持现有的后台执行方式，耗时操作继续遵守现有的取消与缓存路径。
- **发布由维护者负责。** 不要修改版本号（`packaging/QuickLook.Plugin.Metadata.config`、`*.csproj`、README、`docs/*`），不要运行 `tools/release.py`，不要提交 `artifacts/`、`bin/`、`obj/` 或 `*.local.md`。

### 3. 测试

- 运行 `dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj`，全部测试必须通过。
- 逻辑改动需要在 `tests/PhotoExifPreview.Tests` 中新增或更新 xUnit 测试；测试使用合成的样例文件，不要把真实个人照片加入测试集。
- 格式 / 解码改动：请说明验证方式，例如用命令行工具验证（`dotnet run --project src/PhotoExifPreview.Cli -- <文件> --out-dir out --all-tags`）。
- 界面或 Windows 原生库路径的改动请在 Windows 上测试，并在 Pull Request 中说明已确认的内容和仍需确认的部分。
- CI（`.github/workflows/build.yml`，ubuntu + windows）必须通过：单元测试通过且 `./packaging/pack.sh` 打包成功。

### 4. 界面文案与多语言

- 所有用户可见的文案都必须同时支持 **简体中文（源文案）、繁體中文和 English**——新增或修改文案时，按现有的 `UiText` / `Localized.Pick` 模式三处一起改。
- 繁體中文由 `ChineseTraditional.cs` 里的短语表和字符映射从简体转换而来。新增简繁不同的字或词时，要在映射表里补充，并在测试里覆盖有代表性的文案。
- 命令行工具（`--lang zh | zh-tw | en`）和自动语言检测（`UiLanguageDetector`，`CurrentUICulture` → `InstalledUICulture` → Win32）必须保持正常。

### 5. 地名数据与汉化规则

- 地名数据**只从原始数据源生成**（GeoNames，CC BY 4.0；Natural Earth，公有领域），由 `tools/geonames/build_geo_data.py` 生成；不要复制第三方整理好的 geodata。
- 如果你重新生成了数据集，需要把全部数据分片（`src/PhotoExifPreview.Core/Geo/geo-data.bin.gz.part*`）一并提交，保持加载器的格式版本同步；数据源变化时更新 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) 中的署名。
- 中文界面下所有国家的国家与省/州名都显示中文；中国大陆、香港、澳门与台湾按大陆官方命名显示中文地名：`台湾省`（繁体 `台灣省`）、`香港特别行政区`（繁体 `香港特別行政區`）、`澳门特别行政区`（繁体 `澳門特別行政區`），国家字段均为 `中国`。其他国家的城市与区 / 街道保留英文原名。不接受政治性错误的标注。
- 修改缓存格式或数据集格式时，要提升格式版本号，避免继续使用旧缓存。

### 6. 文档

- 同一个 Pull Request 里要**同时更新英文和中文文档**并保持一致：
  `README.md` / `README.zh-CN.md`、`docs/SUPPORT.md` / `docs/SUPPORT.zh-CN.md`、
  `docs/TESTING.md` / `docs/TESTING.zh-CN.md`、`docs/ROADMAP.md` / `docs/ROADMAP.zh-CN.md`。
- 新增或修改测试后，同步更新 README 和测试文档里的测试数量。
- 格式相关改动：更新 `docs/SUPPORT*.md` 的支持矩阵和 `docs/TESTING*.md` 的格式矩阵；只有真正在 Windows 上确认过的格式才能标为已验证。
- 项目通行的文案规范：
  - 现在使用的相机统一写作 `Sony Alpha 7 V（ILCE-7M5）`（英文：`Sony Alpha 7 V (ILCE-7M5)`）；
  - 不要写「优先适配 Alpha 7 V」「首要支持」之类的优先级说法；
  - 作者段落只提维护者现在使用的相机，不再罗列以前用过的机身；
  - 功能特性保持简短：加粗关键词 + 一句话说明，细节放到 `docs/SUPPORT`；
  - 贡献征集单独成段；
  - 发布说明先英文、后简体中文（由维护者撰写）。

### 7. 提交信息与 Pull Request

- 提交信息沿用现有的 Conventional Commit 风格：`feat:`、`fix:`、`docs:`、`chore:`、`ci:`，可带范围，例如 `feat(panel): …`——简洁、祈使句、一次提交只做一件逻辑上的事。
- Pull Request 合入目标分支为 `main`，并按 Pull Request 模板填写：
  - 改了什么、为什么改，并关联对应 issue；
  - 运行了哪些命令及结果（`dotnet test`、命令行验证、`./packaging/pack.sh`）；
  - 涉及界面或原生库时，做了哪些 Windows 实测；
  - 确认英文和中文文档都已更新；界面可见的改动请附截图。
- Pull Request 里不要带二进制文件、构建产物、样片照片或个人数据。
- 提交 Pull Request 即表示你确认本次贡献满足以上条件，并以 GPL-3.0 授权。无需另行签署 CLA。
- 每个 Pull Request 都会由维护者审核，CI 必须通过；合并前维护者可能会要求修改，或对提交做调整 / 压缩合并。
- 请保持尊重，友善讨论。

---

## 不接受的情况

- 修改或删除许可文件、第三方组件说明的 Pull Request。
- 网络请求、遥测、统计或在线依赖。
- 修改原始照片文件（评分写入 `.xmp` 附件，预览操作只在内存中进行）。
- 在仓库中提交版本号改动、发布产物、构建输出或本地笔记。
- 把个人照片、RAW 样片或私人元数据提交到 git；未经照片所有者许可提供样片。
- 新增格式或机型支持但没有样片、也无法验证改动。
- 修改上述地名汉化规则（包括政治性错误的标注）。

---

## 构建与测试速查

只需要 .NET 8 SDK（macOS / Linux / Windows 均可）：

```bash
# 单元测试（合成样例）
dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj

# 用你自己的 RAW 文件做端到端冒烟测试（文件不会被提交）
PHOTOEXIF_TEST_ARW="/path/to/your.ARW" \
  dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj

# 命令行验证：打印 EXIF、写出预览图与报告
dotnet run --project src/PhotoExifPreview.Cli -- /path/to/photo.ARW --out-dir out --all-tags
#    加 --lang en 或 --lang zh-tw 可切换报告语言

# 打包 .qlplugin（输出到 artifacts/）
./packaging/pack.sh
```

完整的 Windows 测试矩阵与发布回归清单见[测试计划](docs/TESTING.zh-CN.md)，项目结构与源码说明见 [README.zh-CN.md](README.zh-CN.md#从源码构建与测试)。
