# 后续修改计划

[English](ROADMAP.md) | **简体中文**

状态：v1.15.0（2026-12-28）。与[支持说明](SUPPORT.zh-CN.md)、[测试计划](TESTING.zh-CN.md)配套阅读。
优先级：**P0** = 阻碍可信发布；**P1** = 下一个功能版本；**P2** = 有空再做。⬜ 未开始，✅ 已完成。

## P0 — Windows 验证与修复

- ✅ **v1.6.2 真实 Windows 回归已确认（2026-12-24）：** 用户已在 Windows 实机确认 GPS 地名行（国家 / 省州 / 城市 / 区街道）与 EXIF 面板显示正常。
- ⬜ 在 Windows 10/11 x64 + QuickLook 4.6.0 上安装 v1.6.2 `.qlplugin`，完整跑一遍 T1 冒烟清单（[测试计划 §3](TESTING.zh-CN.md#3-t1--windows-冒烟测试第一优先级必须通过)）。
- ⬜ 验证 WPF 面板渲染（字体、深色配色、滚动、切换按钮、`I` 快捷键），修复与设计不符的地方——目前界面只在 macOS 上编译检查过。
- ⬜ 验证 Windows 原生 DLL 路径：LibRaw 缩略图/半尺寸解码（CR3/ORF/RW2 样片）、libheif 的 HEIC/AVIF 解码与 libde265 的 CR3 HEVC 解码；确认缺少 VC++ 2015–2022 x64 运行库时的提示信息。
- ⬜ 截取真实 Windows 截图（中文 + 英文界面、Alpha 7 V ARW + EXIF 面板）补充到两个 README。

### Windows 实机测试发现（2026-12-21，v1.2.0）

- ✅ Sony Alpha 7 V（ILCE-7M5）ARW、iPhone HEIC、Nikon NEF 在 Windows 上预览与 EXIF 面板均正常。
- ✅ **已修复：部分 Canon CR3 打不开。** 问题出现在一批 CR3（32.3 MP，传感器 6960 × 4640，约 41 MB，方向 8）。CRX 容器的 `PRVW` 盒里是普通 JPEG（1620 × 1080，`FF D8 … FF D9`，735,965 字节）而不是 HEVC，导致 `EmbeddedPreviewExtractor`（只支持 TIFF / RAF）返回 null、`Cr3HevcPreview` 找不到 `hvcC`、LibRaw 0.21.1 不认识该机身、WIC 回退也解不了 CR3。现在 `EmbeddedPreviewExtractor` 会解析 CRX 的 `PRVW` 盒（前 4 MiB；宽/高/长度字段；payload 以 JPEG 开头）并取最大的 JPEG 预览——任意带 JPEG 预览的 CR3 都能用，不依赖 LibRaw 是否认识新机身；HEVC（`hvcC`）payload 的 `PRVW` 盒仍交给 `Cr3HevcPreview`。单元测试构造合成 CRX 文件（JPEG 预览、HEVC payload、截断盒、两个 PRVW 盒、管线路由）；用真实 CR3 样片经 CLI 验证（`CR3 PRVW · 1620 × 1080 · 预览尺寸`，应用方向 8），并用旧款 CR3 样片回归；待用下一个版本在 Windows 界面中确认。
- ✅ **已解决：Canon CR2 在 Windows 上预览很暗。** 问题出现在 2016 年文件夹里的 Canon CR2（如 `IMG_0069.CR2`；该文件夹 162 个 CR2 结构相同；在 macOS 上 IFD0 全尺寸预览 5184 × 3456、2,590,969 字节、平均亮度 ≈ 139/255，提取正常）。未改动 CR2 相关代码——在 Windows 上装 v1.2.1 后已恢复正常。若再次出现，先看左下角来源徽标（`相机内嵌 JPEG · TIFF JPEG Strip · 5184 × 3456 · 全尺寸` 还是 `LibRaw …` / `系统 WIC / RAW 扩展（回退）`）确认 Windows 实际走的路径。
- ✅ **已修复：中文 Windows + 中文 QuickLook 下插件界面显示英文。** `UiText.DetectLanguage()` 原先只检查 `CultureInfo.CurrentUICulture`（与 QuickLook 自身 `TranslationHelper` 读的是同一个值；v1.0.0 是纯中文，v1.1.0 起按 CurrentUICulture 切换）。现在统一走 `UiLanguageDetector`：CurrentUICulture → `CultureInfo.InstalledUICulture` → Win32 `GetUserDefaultUILanguage()`（主语言 0x04 = 中文；zh-CN / zh-SG → 简体中文，zh-TW / zh-HK / zh-MO → 繁體中文），保证中文显示语言一定出现中文。单元测试覆盖整条回退链；待用下一个版本在中文 Windows 实机上确认。
- ✅ **新增繁体中文（繁體中文）界面。** zh-TW / zh-HK / zh-MO / zh-Hant* 显示语言不再当简体处理，改为显示繁體中文：新增 `UiLanguage.ChineseTraditional` 与 `ChineseTraditional.cs`（台湾/香港用词短语表，如 文件 → 檔案、信息 → 資訊、软件 → 軟體、扩展 → 擴充功能、插件 → 外掛程式，再加简体 → 繁体字符映射），在 `Localized.Pick` 内统一转换，界面、EXIF 标签、枚举值、徽标、错误提示全部覆盖；WPF 字体列表加入 Microsoft JhengHei 供繁体 Windows 使用；CLI 支持 `--lang zh-tw` / `zh-Hant`。单元测试覆盖代表性文案与语言检测。

- ✅ **已修复：竖拍 JPEG 打开时窗口是横向、照片两侧出现黑边。** `PreviewSizing` 探测 WIC 头得到存储方向尺寸（如 7008 × 4672）却没考虑 EXIF Orientation，界面再把照片转正（方向 8/6）放进横向画布，于是两侧留黑边。现在尺寸探测会读取 JPEG APP1 的 Orientation（前 256 KiB），方向 5–8 时交换宽高；CR3 的 JPEG 预览（`PRVW` 盒里没有 TIFF 方向标签）用同样思路从容器读取 RAW 方向。RAW 文件原本就按 IFD0 方向得到竖版窗口。已用 56 张实拍文件验证头部探测（29 张方向 8、2 张方向 6、25 张横向）；待用下一个版本在 Windows 界面确认。

- ✅ **已修复：部分 Canon JPEG 不显示镜头型号。** 部分机内 JPEG（如竖拍的 `IMG_0107.JPG`）把 `LensModel` / `LensSpecification` / `BodySerialNumber` / `CameraOwnerName` / `ExposureMode` / `WhiteBalance` / `SceneCaptureType` / `CustomRendered` 以及对比度等色调标签写在 **IFD0** 而不是 Exif IFD；`ExifReader` 只查 Exif IFD，导致镜头行（机身下方与「器材」段）、机身序列号以及这些拍摄枚举为空。现在解析先查 Exif IFD，找不到再回退到 IFD0（仅限 RAW 的传感器网格 / Sony / BitsPerSample 查找保持不变）。已用真实 `IMG_0107.JPG` 与抽查的 20 张 JPEG 验证（全部显示 `EF24-105mm f/4L IS USM`）；新增构造 IFD0 镜头 TIFF 的单元测试。

- ✅ **星级评分编辑（v1.2.14）。** 按 `Ctrl` + `0`–`5` 或点击面板星星，把 `xmp:Rating` 写入 Lightroom 风格的 `.xmp` 附件（已有附件原地更新并保留其他字段；没有附件时新建 `NAME.xmp`；绝不修改照片本身）。评分显示在面板与照片左上角 ★ 徽标中，并同步刷新内存 / 磁盘缓存。新增 10 项单元测试（共 230 项）；WPF 交互待在 Windows 上确认。
- ✅ **顶部参数卡片固定为 2 × 2 布局。** 第一行：`等效焦距` + `光圈`；第二行：`快门` + `ISO`。不再显示曝光补偿卡片（仍保留在「拍摄参数」段）；缺失值显示 `—`，位置不跳动。（v1.2.12）卡片数值字号放大到 19；相机型号加粗并与此同字号，镜头行同字号。（v1.2.13）
- ✅ **顶部焦距卡片改为显示等效 35mm 焦距。** 参数卡片显示 `等效焦距`（英文 `35mm equiv.`），取 `Focal35`；真实焦距仍保留在「拍摄参数」里的焦距与 35mm 等效焦距两行。相机没有写 EXIF `FocalLengthIn35mmFormat` 时（如 APS-C 1.6× 机身），`ExifReader` 用 `FocalPlaneXResolution` + `FocalPlaneResolutionUnit` + EXIF 图像尺寸推算等效焦距（24 mm → 38 mm，28 mm → 44 mm；全画幅 24 mm → 24 mm；Alpha 7 V 直接读 EXIF 标签）。新增焦距平面 TIFF 单元测试。已在 Windows 界面确认（v1.2.4）。

- ✅ **镜头规格格式化与从 TIFF SubIFD 读取 RAW 位深（Apple ProRAW DNG）。**
  `LensSpecification`（0xA432，四个 RATIONAL）改为可读格式，不再显示 MetadataExtractor 的原始分数——iPhone ProRAW DNG：`2.22-16.89mm f/1.78-2.8`（原 `1551800/699009-1081/64mm f/1.8-2.8`）；最小=最大时合并（`70mm f/4`），光圈为 0 时省略（显示 `24-105mm`）。新增 `TiffSubIfdReader`，通过标签 0x014A 解析 TIFF SubIFD，读取 CFA / LinearRaw SubIFD 的 `BitsPerSample`，RAW 位深取传感器数据而不是 IFD0 的 8-bit 预览：iPhone ProRAW DNG 现显示 `10-bit` / `位深 10 bit`（原 `8-bit`），Sony Alpha 7 V ARW 仍为 14-bit。备注：Sony Alpha 7 V 的 ARW/JPG EXIF 只有 `BodySerialNumber`（0xA431），没有 `LensSerialNumber`（0xA435），所以面板对这类文件不显示镜头序列号是正确的（部分其他机身存有该标签并正常显示）。新增 5 项单元测试（共 220 项）。

## P1 — 查看器缩放快捷键与面板状态记忆 — 下一个版本已实现

- ✅ 按 `1`：把照片切换到 **100%**（1 位图像素 = 1 DIP）；再按一次回到适应窗口。
- ✅ 按住 **Ctrl** 缩放：Ctrl + 鼠标滚轮（以指针为中心）与 Ctrl + `+` / `-`（以视图中心），范围 5%–800%；放大后按住左键拖动或用滚轮平移（Shift + 滚轮横向）；右下角徽标显示缩放百分比；切换照片时恢复适应窗口。
- ✅ 按 `I`（或右上角按钮）隐藏 EXIF 面板的状态现在会被记住：通过 QuickLook 的 `SettingHelper` 保存（域 `QuickLook.Plugin.PhotoPro`，文件 `%AppData%\pooi.moe\QuickLook\QuickLook.Plugin.PhotoPro.config`），下一次预览以及重启 QuickLook 后都保持隐藏/显示。这部分是纯 WPF 代码、没有单元测试，待在 Windows 界面确认。
- ✅ **置顶按钮**：右上角信息按钮旁新增 `置顶` / `Pin on top` 按钮，点击切换 QuickLook 预览窗口的 `Topmost` 并写入 QuickLook 自己的 `Topmost` 设置，下次预览和重启后都保持置顶；激活时显示 `已置顶` / `Pinned`。纯 WPF 代码，待在 Windows 界面确认。
- ✅ **已修复：隐藏 EXIF 面板后窗口宽度仍是显示信息时的宽度。** `Plugin.Prepare` 计算首选窗口大小时总是加上 348 px 的面板宽度，导致按 `I` 隐藏面板后下一次打开预览仍按显示面板的宽度开窗（照片两侧多出空白）。现在只在面板显示时才把面板宽度计入首选宽度。

## P1 / P2 — 下一阶段计划（2026-12-24 排序）

按优先级从高到低排列；✅ 已完成，⬜ 未开始。

| 顺序 | 优先级 | 项目 | 内容与验收要点 |
| --- | --- | --- | --- |
| 1 | ✅ 已完成 | 真实 Windows 回归（v1.6.2） | 用户已在 Windows 实机确认 v1.6.2 的 GPS 地名行（国家 / 省州 / 城市 / 区街道）与 EXIF 面板显示正常（2026-12-24）。 |
| 2 | ✅ 已完成（2026-12-25） | Windows CI | `.github/workflows/build.yml` 改为 `ubuntu-latest` / `windows-latest` 矩阵，两端并行跑 `dotnet test` + `pack.sh`；`pack.sh` 增加 `python` 回退与无 `zip` 时用 Python `zipfile` 打包（Git Bash 兼容）；仅 ubuntu 任务向 Release 上传资产，避免重复上传。 |
| 3 | ✅ 已完成（2026-12-25） | 图片旋转 | 已实现：`R` 顺时针 / `Shift+R` 逆时针旋转 90°，`Ctrl+R` 重置回 EXIF 方向；右上角「旋转 (R)」按钮顺时针旋转。只影响当前预览、不写回照片，切换照片后恢复默认；适配旋转后的 90°/270° 宽高交换与缩放 / 拖动平移坐标，右下角徽标显示旋转角度（`旋转 90°` / `Rotated 90°`）；WPF 交互待在 Windows 界面确认。 |
| 4 | ✅ 已完成（2026-12-24） | 中国大陆地区地名汉化 | 已实现：**数据只从原始数据源自行生成**（GeoNames `cities500` 内嵌中文别名 + `CN` 全量数据 ADM2/ADM3/ADM4 官方全称 + `admin1CodesASCII` + `countryInfo`；官方省名表；OpenCC 生成繁体；`pypinyin` 在多个中文别名中按拼音匹配英文名）；中文界面（简 / 繁）下中国大陆显示官方全称 `中国 / 浙江省 / 杭州市 / 米市巷街道`、`中国 / 河南省 / 洛阳市 / 洛龙区`、`瀍河回族区`（保留民族自治全称）、`中国 / 云南省 / 碱水 / 桂山`，英文界面保持英文。**港澳台按大陆官方命名**：台湾 `台湾省`（繁 `台灣省`）、香港 `香港特别行政区`（繁 `香港特別行政區`）、澳门 `澳门特别行政区`（繁 `澳門特別行政區`），国家/地区字段均为 `中国`；最近点为港澳台时优先在本地区内选城市（避免澳门被珠海、香港被深圳抢走）。16,478 条港澳台/大陆记录中 15,285 条有中文名，其余回退英文。数据集格式 v3（gzip 约 4.66 MB，安装包约 8.3 MB），磁盘缓存格式升到 5，新增 8 项单元测试（共 268 项）；另生成 Immich 原始点集汉化包工具 `tools/geonames/build_immich_geodata.py`。 |
| 5 | ✅ 已完成（2026-12-25） | Issue 模板 | 已新增 `.github/ISSUE_TEMPLATE/bug_report.yml`（问题反馈，含 Windows / QuickLook / 插件版本、格式、复现步骤、日志与隐私提醒）与 `sample_submission.yml`（样片提交，含机型 / 格式 / 压缩 / 分享链接 / 隐私与授权确认）及 `config.yml`。 |
| 6 | P1 | README 截图与 GIF | 在 Windows 实机截取简体中文 / 繁體中文 / English 界面、完整 EXIF 面板（含 GPS 地名行）的 Alpha 7 V ARW 样张图，补充到两个 README，并录一段简短演示 GIF。 |
| 7 | ✅ 已完成（2026-12-25） | 其他国家 / 地区只汉化国家与省州 | 已实现：所有国家的国家与 admin1 省/州名从原始 GeoNames `alternateNamesV2`（按 `admin1CodesASCII` / `countryInfo` 的 geonameid 匹配，优先 preferred、非 short、非口/历史）取中文并用 OpenCC 转繁体；4,055 个目标 id 中 2,589 个匹配，其余回退英文；城市与区街道**有意保留英文原名**（理由见 README：字面翻译常与当地/游客/中文网络实际叫法不符，如 Auckland City、Mission Bay）。新增 1 项单元测试（共 275 项），缓存格式升到 6。 |
| 8 | ✅ 已完成（2026-12-25） | 自动化发布 | 新增 `tools/release.py <版本> --notes-file <说明>`：同步版本号（metadata、两个 `.csproj`、README/docs）→ `dotnet test` + `pack.sh` → commit → 建 draft Release → push 触发 CI 附加资产 → 下载 `SHA256SUMS.txt` 回填说明 → 设为 Latest；已通过 `--help` 与语法检查，首次实际使用将随下一个版本验证。 |
| 9 | ✅ 已完成（2026-12-24） | 直方图 | 已实现：`H` 键或右上角「直方图 (H)」在右侧面板机型与镜头行下方显示 / 隐藏直方图，直方图右上角按钮可切换「RGB 三色」（RGB + 亮度）与「纯白」（仅亮度）；默认关闭，显示状态与色彩模式经 `SettingHelper` 记住；后台从预览位图（超过 1024 px 先缩放）采样至多约 20 万像素到 256 箱的 `HistogramData`（Rec.709 亮度），WPF `HistogramView` 用矢量绘制；新增 4 项单元测试（共 272 项）；WPF 交互待在 Windows 界面确认。 |

数据来源原则：所有中文地名只从原始数据源自行生成（GeoNames cities500 / alternateNamesV2 / admin1CodesASCII / admin2Codes / countryInfo，可选 GeoNames CN 全量数据；Natural Earth 国界），不复制第三方生成的地理数据；GeoNames 署名保留在 `THIRD-PARTY-NOTICES.md`。中文界面下港澳台统归中国：台湾写作「台湾省」（繁体「台灣省」），香港写作「香港特别行政区」（繁体「香港特別行政區」），澳门写作「澳门特别行政区」（繁体「澳門特別行政區」），不得出现政治性错误写法；繁简转换表需覆盖「台湾省→台灣省、香港特别行政区→香港特別行政區、澳门特别行政区→澳門特別行政區」。

排序说明：先完成实机回归并补齐工程护栏（Windows CI、Issue 模板），再做直接可见的预览功能（图片旋转），之后做工作量最大的中国地名汉化及其国际扩展；README 截图/GIF、自动化发布与直方图排在后面。

## P1 — 离线逆地理编码（GPS → 英文地名）— v1.6.2 已实现

- ✅ **位置段显示英文国家 / 省州 / 城市 / 区（街道）。** `GeoGeocoder` 内嵌由 `tools/geonames/build_geo_data.py` 生成的紧凑数据集（GeoNames cities500 + admin1CodesASCII + countryInfo，CC BY 4.0；Natural Earth 1:50m Boundaries 栅格化为 0.25° 国家回退图，公有领域）。25 km 内人口最多的居民点为城市（每个地点存人口与 feature code），同一省/州内最近的本地地点为区 / 街道（如 Mishixiang / Tribeca / Eifuku）。25 km 内没有任何居民点的偏远地区，会在 150 km 内找最近的有常住人口的居民点，给出省/州与近似城市，并把该省/州内最近的本地地点作为区 / 街道（如云南乡村的 Canon CR3 照片 → Yunnan / Jianshui / Guishan）；再远才只给国家。第一次遇到 GPS 照片时懒加载，不联网。地名目前始终英文（不做中文化），其余标签仍随界面语言本地化。缓存格式版本升到 4（地名数据集格式版本 2）。新增 30 项单元测试（共 260 项）；CLI 用合成 GPS TIFF 验证 zh / zh-TW / en 输出，待 Windows 实机用真实 GPS 照片确认。
- ⬜ 如果要中文化：从 GeoNames `alternateNamesV2` 筛 `zh-Hans`/`zh-Hant` 映射（数据包 10–30 MB，需权衡体积与冷启动），或按需下载语言包。

### 注意事项：最近点逆地理编码的国界精度问题（2026-12-24）

- **Immich 的规则与已知问题**：Immich 的 `reverseGeocode()` 在 25 km 内按 `earth_distance` 取最近 1 个 `geodata_places` 点，国家 / 州 / 城市都取自这个点；只有 25 km 内没有任何点时才用 Natural Earth 国界多边形兜底。`loadCities500()` 会过滤 PPLX（澳大利亚除外）和 PPLH。因此 25 km 内的国家归属实际是点的 Voronoi 区域而不是真实国界——梵蒂冈城点 `(41.9027, 12.4541)` 位于罗马市内，会让罗马 Prati / Pantheon / Trastevere 等地的照片被识别为 Vatican（截至 latest v4.0.1 仍存在；上游 #16771 / #22325 / #26850 均按设计或重复关闭；已在 [immich-app/immich#34509](https://github.com/immich-app/immich/issues/34509) 提交复现与修复建议）。
- **对我们的启示**：当前「25 km 内人口最多选 City」避免了罗马照片被梵蒂冈捕获（Rome 231 万 > Vatican 829），但真正在梵蒂冈 / 圣马力诺 / 摩纳哥境内拍的照片以及边境地区仍可能归错；港澳台已通过「最近点属于港澳台时优先在本地区选城市」规避珠海 / 深圳抢走澳门 / 香港；将来做其他地区地名汉化或提升准确度时，需要加入国界多边形（Natural Earth 10m）校验 / 飞地判断，而不是只靠最近点；任何点集过滤或增补都必须重新评估边界影响。
- **Immich 原始点集汉化**：`tools/geonames/build_immich_geodata.py` 可从同一批原始数据生成 Immich 兼容的 `/build/geodata` 文件夹与 zip（不增删 `cities500` 点，只替换中国大陆与港澳台的中文名称，国家名统一为 中国），默认输出 `artifacts/immich-geodata-zh/` 与 `.zip`。

- ✅ **360° 全景查看（2026-12-31 已实现，待发版）**：集成 QuickLook.Plugin.SphereViewer（MIT）的 MediaDetector / SpherePanel / TiltTrack / Log 与 viewer（Photo Sphere Viewer 5.15.1 + three.js 0.185.1，~1 MB）：XMP `GPano:ProjectionType=equirectangular` 的 JPEG 自动球面显示，Insta360 `.insp`/`.lrv`/`.insv`（`.insv` 需同名 `.lrv`）双鱼眼在线拼接并用相机 IMU 数据摆平地平线；新增 Microsoft.Web.WebView2 依赖（与 QuickLook 自带 HtmlViewer 同版本 1.0.3912.50）；Plugin Priority 20 → 30，高于 SphereViewer(10)，无需再装第二个插件；打包产物增加 `viewer/` 与 WebView2 运行时 DLL，安装包约 9.5 MB。

## P1 — 多语言支持与 QuickLook 自身的多语言机制对齐

> ✅ **2026-12-29 已实现（v1.9.0）**：插件随包 29 个语言块的 `Translations.config`，经 `QuickLook.Common.Helpers.TranslationHelper` 显式路径读取；Core 不再内嵌 UI 文本，全部改为 `LocKeys` + 注入的 `UiLanguage.Get(key)`；`TranslationsConfigTests` 校验 29 个语言块与全部键非空、未知语言回退 en、父语言解析；zh-CN / zh-TW / en 为正式翻译，其余 26 种已补齐完整机器翻译（第一版，欢迎母语者修正）。CLI 支持任意 locale（`--lang ja` 等）。

**现状（v1.2.0 + 下一个版本）**：插件用 `UiLanguageDetector` 检测语言（`CurrentUICulture` → `InstalledUICulture` → Win32 `GetUserDefaultUILanguage()`），用 `Localized.Pick(language, zh, en)` 在两套硬编码字符串间切换：`简体中文`（源文案）、`繁體中文`（由 `ChineseTraditional.cs` 转换）与 `English`；标签与 EXIF 枚举文本分散在 `ExifReader.cs`、`PreviewPipeline.cs`、`LibRawDecoder.cs`、`HeifDecoder.cs`、`Cr3HevcPreview.cs`、`PhotoPreviewPanel.cs`、`UiText.cs`。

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
- ⬜ 在 Windows 上实测：33 MP Alpha 7 V ARW、61 MP ARW、200 MP 线性 DNG、CR3 HEVC 的总耗时、CPU 与内存；据此调整线程数（例如 `de265_set_limit_TID`，低核心笔记本上减少线性 DNG 线程）。
- ⬜ 在真实 QuickLook WPF 宿主中验证后台冻结位图路径（无跨线程异常），并确认大图解码期间窗口仍可交互。
- ⬜ 考虑按当前显示器分辨率 / DPI 决定预览长边，而不是固定 3840 px。

## P1 / P2 — 格式与元数据深度

- ✅ **LibRaw 202611 快照（2026-12-28 已实现，待 Windows 实机确认）**：新增 `Raw23Decoder` 在 RAW 管线层 1d 调用 LibRaw 202611 快照的传感器解码，支持 Sony Alpha 7 V 压缩 RAW 2 / HQ（ARW6）与 Nikon 高效率 / 高效率★ NEF（实测 Z50 II、Z5 II、Z8）。桥接库 `libraw23/raw23_bridge.dll` 由官方 LibRaw 202611 快照源码（commit `a9a14b1970d1`，`0.23.0-Snapshot202611`）+ `tools/raw23/raw23_bridge.cpp` 通过 GitHub Actions `.github/workflows/raw23.yml`（Windows runner + MSVC x64，单线程、无第三方预编译二进制）自行构建；输出线性、已相机白平衡的 16-bit 相机 RGB，插件按相机色彩矩阵行归一化（与 LibRaw `cam_xyz_coeff` / lumen-raw 一致）转换到 sRGB。无法解码时回退内嵌 JPEG / 后续 LibRaw 层并保留提示。新增 12 项测试（共 301 项）；磁盘缓存格式版本升到 8。README / SUPPORT 已写入实测机型。
- ⬜ 征集未验证品牌的真实样片（Nikon NEF 含高效率、Fujifilm RAF、Olympus ORF、Panasonic RW2、Pentax PEF、Samsung SRW、Leica RWL、Hasselblad 3FR/FFF、Phase One IIQ、Leaf MOS、Mamiya MEF、Epson ERF、Minolta MRW、Kodak DCR/KDC、Canon CR3），修复样片暴露的问题；在[支持说明](SUPPORT.zh-CN.md)里逐行标为已验证。
- ⬜ 用样片确认 Phase One / Leaf 预览方向处理（lumen-raw 2.3.3 用同一套 `thumb_flip` 逻辑修复，本插件已实现该逻辑）。
- ✅ **内嵌 ICC 色彩管理（2026-12-28 已实现，待 Windows 实机确认颜色）**：Core 新增 `IccProfile`（解析 ICC v2/v4 矩阵/TRC RGB 配置文件：`curv` / `para`，自动判定 sRGB 等效，Display P3、Adobe RGB 等按色彩空间矩阵 + 传递曲线转换到 sRGB）与 `IccExtractor`（JPEG APP2 `ICC_PROFILE` 分段；HEIC/HEIF/AVIF 的 `colr` 盒 `prof` / `rICC`）。界面解码路径（原图 WIC、RAW 内嵌 JPEG）由管线把源 ICC 字节附在 `PreviewResult.SourceIccProfile`，WPF 用 `ColorConvertedBitmap` 转成 sRGB 再旋转/显示（失败时回退未转换位图）；libheif 像素路径由 Core 直接 `ConvertToSrgb`。没有内嵌 ICC 但 EXIF ColorSpace = Adobe RGB（或 Interoperability Index R03）时使用内置生成的 Adobe RGB (1998) 配置文件（自建 ICC v4，macOS ColorSync / ExifTool 验证可识别）；内嵌 ICC 优先于 EXIF 标记。面板「图像与文件」新增「ICC 配置文件」行（无 ICC 但 EXIF 标记 Adobe RGB 时显示 `Adobe RGB（EXIF 标记）`），来源徽标追加 `Display P3 → sRGB` / `Adobe RGB → sRGB`；CLI 报告新增 ICC 配置文件 / 色彩管理行；磁盘缓存格式版本升到 7（旧缓存自动失效重建）。新增 14 项测试（共 289 项）；真实 iPhone HEIC 已确认识别 Display P3（`Display P3 → sRGB`），A7M5 ARW/JPG（sRGB）不做转换。Windows 实机上 iPhone HEIC 与 Adobe RGB 相机 JPEG 的实际颜色待确认。
- ✅ **深色 / 浅色主题适配（2026-12-30 已实现，待发版）**：新增 `UiTheme`，优先读取 QuickLook 自身的 `AppTheme` 设置（0 自动 / 1 浅色 / 2 深色），否则读取 Windows 应用主题（`OSThemeHelper.AppsUseDarkTheme`）；`PhotoPreviewPanel` 的 12 个配色画刷与 `HistogramView` 的网格/填充/背景按主题切换为深色或浅色（白底深字）配色，跟随宿主主题而非仅系统主题。
- ✅ **更多元数据（2026-12-29 已实现，v1.11.0）**：`SonyLensIds`（ExifTool Sony/Minolta LensType 表，241 条）将 Sony MakerNote 数字 Lens ID（0xB027，65535 除外）映射为镜头名，EXIF 缺少 `LensModel` 时用作镜头显示，并在「器材」中显示 `Lens ID (Sony)` 行；新增 **IPTC** 分组（标题、提要、说明、关键词、作者/署名、作者头衔、鸣谢、来源机构、版权声明、创作日期、国家、省/州、城市），来自 JPEG APP13 等 IPTC 目录；「位置」新增 GPS 拍摄方向（`GPSImgDirection`）、目标纬度/经度/方位/距离、轨迹方向（`GPSTrack`）与速度（`GPSSpeed`），角度标注真北/磁北，速度单位 km/h / mph / kn。新增 22 个翻译键（273 键 × 29 语言），4 项测试（共 311 项）。
- ✅ **读取 XMP 星级评分**：从照片旁边的 Lightroom 风格 `.xmp` 附件（`IMG_0001.CR3` 对应 `IMG_0001.xmp`，也支持 `IMG_0001.CR3.xmp`；附件优先，照片本身无法解析时也能读到）或文件内嵌 XMP（JPEG APP1 XMP、DNG / CR3 / ARW 内的 XMP 包）读取 `xmp:Rating`（0–5）。面板在文件名下方显示 `评分` 与 ★★☆☆☆ 和 `n/5`，CLI 报告同样输出，并写入磁盘缓存（缓存格式版本 2）。损坏的附件文件会被忽略。新增 7 项单元测试（共 220 项）；已用真实 Sony ARW + Lightroom 附件验证（评分 3 → ★★★☆☆）。
- ⬜ HEIC/AVIF：用真实手机样片验证 10-bit 与 grid 图；确认 libheif 的 irot/imir 变换。
- ✅ **HDR HEIC 支持（2026-12-30 已实现，待发版）**：调研真实 iPhone 15 Pro Max HDR HEIC 样片：主图为 8-bit SDR HEVC（Display P3 ICC），另含 `urn:com:apple:photo:2020:aux:hdrgainmap` 辅助图与 XMP `HDRGainMapHeadroom=5.300947`；libheif 1.12 解码主图即 SDR 正确渲染（配合 ICC P3→sRGB）。新增 `HdrHeic`：解析 Apple gain map 元数据（Headroom/Version/Aux 类型），对主图为 PQ（16）/ HLG（18）的 HDR HEIC 做 BT.2408 203 nit 参考白 + 高光滚降 → BT.2020→sRGB 色调映射（`HeifDecoder` 通过 libheif `nclx` 检测 transfer 后调用）；面板「图像与文件」新增 `HDR 元数据` 行（如 `HDR gain map · 5.301× headroom`），HEIC 解码徽标追加 `HDR PQ → SDR` / `HDR HLG → SDR` / `HDR gain map 5.3× · SDR`；新增 6 项测试（共 317 项），磁盘缓存格式升到 10。真实 iPhone HDR HEIC 已确认元数据识别；Windows libheif 路径下的渲染待实机确认。
- ⬜ **逆地理编码国界精度（下一步）**：引入国界多边形校验（Natural Earth 10m）与飞地/边境判断，替代只靠最近点的国家归属（如梵蒂冈、圣马力诺、摩纳哥、珠海/澳门、深圳/香港等），配套单元测试与新版数据集。
- ⬜ GoPro GPR / Sigma X3F / ARRI RAW 在没有可靠解码方案前保持不支持（与 lumen-raw 相同）。

## P1 / P2 — 性能与缓存 — v1.2.8 已实现

- ✅ **进程内 LRU 预览缓存**（`PreviewCache.Shared`，跨实例——QuickLook 每次预览都会创建新的插件实例）：最多 10,000 条 / 2 GB 安全上限（实际上不设上限——拍更大照片的机器内存也更大）的 `PreviewResult`（EXIF 元数据 + 内嵌 JPEG 字节或 RGB 像素），键为绝对路径 + 文件长度 + 修改时间 + 界面语言，按最近最少使用淘汰；`PreviewPipeline.BuildCached` 命中时跳过 EXIF 解析、容器解析与解码。
- ✅ **解码位图缓存**（`RenderCache`，最多 512 条 / 4 GB 安全上限，按每像素 4 字节计重）：保留最近若干张冻结的预览位图，来回翻看最近的缓存照片时也跳过 JPEG / WIC 解码。（缓存的是当前预览解码尺寸，长边 ≤ 3840 px。）
- ✅ **预取相邻照片**（`PreviewPrefetcher`）：当前照片就绪后，后台任务按资源管理器名称排序（`StrCmpLogicalW` 自然排序）把同文件夹的**前 2 张与后 2 张**（由近到远：后 1、前 1、后 2、前 2）构建并渲染进内存缓存、磁盘缓存与位图缓存；共用当前预览的 `CancellationToken`，用户切换照片后立即停止。文件夹列表缓存 8 个目录。
- ✅ **持久化磁盘缓存**（`PreviewDiskCache.Shared`）：`%LocalAppData%\pooi.moe\QuickLook\PhotoProCache\*.qlpc`，20 GB 安全上限（仅超过上限时按最后写入时间最旧优先淘汰），键与内存缓存相同并哈希为文件名，临时文件原子写入，带版本的二进制格式，损坏条目会被删除并按未命中处理；所有 I/O 异常都被忽略。重启 QuickLook 后也能秒开，对慢速 NAS / 云盘目录尤其有用。
- 基准测试（macOS，Synology CloudStorage）：CR3 冷启动 563 ms → 内存命中 0 ms / 磁盘命中 2 ms；ARW 23 ms → 0 / 1 ms；JPEG 20 ms → 0 / 0 ms。缓存单元测试覆盖：LRU 顺序、字节预算、语言隔离、键失效、磁盘往返、磁盘淘汰、损坏条目、`BuildCached` 内存 → 磁盘 → 重建流程。

## P2 — 工程与社区

### 依赖更新目标：所有依赖每月更新一次（2026-12-29 起）

- ✅ **定时检查**：`.github/workflows/monthly-deps.yml` 每月 1 日（UTC）自动检查 NuGet 过期包与 LibRaw 上游 master（对比 `raw23.yml` 中固定的 `LIBRAW_COMMIT`），自动创建/更新带勾选清单的 Issue「月度依赖更新 YYYY-MM」；`.github/dependabot.yml` 每月为 NuGet 与 GitHub Actions 自动开 PR。
- 每月清单：① 审阅并合并 Dependabot PR / 升级过期 NuGet 包；② 若 LibRaw 有新的月度快照，更新 `LIBRAW_COMMIT`、运行 `build-raw23` 重建 `raw23_bridge.dll` 并替换 `native/raw23/`；③ 检查原生运行库 `Sdcb.LibRaw.runtime.win64`、`FileOnQ.Imaging.Heif`（libheif / libde265 / dav1d）与 .NET SDK / QuickLook.Common；④ `dotnet test` + `pack.sh` 通过；⑤ 有变化时按 `tools/release.py` 发版并同步文档。

- ✅ 每个 Release 增加 `SHA256SUMS.txt` 资产（并在说明里列校验和），与 lumen-raw 一致（自 v1.2.11 起）。
- ⬜ 精简安装包：审查复制进包的约 80 个 `netstandard` facade DLL，只保留 .NET Framework 4.6.2 真正需要的。
- ✅ **设计 / 修图工程文件预览（预览版 4.1.0-beta.1，2027-01-02；beta.2 增加 Lab 模式解码、16 位 ZIP 预测与 `.psdt`；beta.3 更新依赖：MetadataExtractor 2.10.0、CodePages 10.0.16、WebView2 1.0.4443.33、测试 SDK 18.13 / xunit 2.9.3、GitHub Actions checkout v7 / setup-dotnet v6 / upload-artifact v7；beta.4 增加 PSD 图层名称 / 不透明度（「图层」区，Unicode `luni` 名称）与 AI 文件 Flate 压缩 XMP 元数据支持；beta.5 修正 1 位位图极性（置位为黑，对照 psd-tools 核实）并支持 32 位浮点 ZIP 预测）**：只读预览 Photoshop `.psd` / `.psb` / `.psdt`（解码合成图像：原始 / RLE / ZIP 压缩，RGB / 灰度 / CMYK / 索引色 / 位图 / 双色调 / Lab，8 / 16 / 32 位，解码时按长边抽稀；多通道回退内嵌 JPEG 缩略图；文档元数据来自文件头、图像资源与 XMP）、Illustrator `.ai`（PDF 兼容格式：XMP + 最大内嵌 JPEG；纯矢量文件只显示文档信息）、Lightroom 目录 `.lrcat`（内置只读 SQLite 解析器：目录版本、照片 / 文件夹 / 收藏夹数量）、Krita `.kra` 与 Sketch `.sketch`（内嵌预览图）。工程文件隐藏评分行、直方图与「没有 EXIF」提示。磁盘缓存格式升到 11；新增 35 项测试（共 318 项）。
- ✅ 展开「全部 EXIF 标签」时才构建标签行（v1.6.3，首次展开时懒加载；面板构建不再提前创建全部标签控件）。
- ✅ 上游列表：README 插件目录链接 PR [QL-Win/QuickLook#2120](https://github.com/QL-Win/QuickLook/pull/2120) 已合并（2026-12-20）；Photo Pro 已加入 wiki [Available Plugins](https://github.com/QL-Win/QuickLook/wiki/Available-Plugins)（2026-12-21，wiki 提交 `7072c4f`）；PR [#2122](https://github.com/QL-Win/QuickLook/pull/2122) 与 Issue [#2123](https://github.com/QL-Win/QuickLook/issues/2123) 因插件列表不在主仓库维护已被维护者关闭。

## 非目标

- 编辑、显影、导出、批量转换——本插件只做 Quick Look 预览 + EXIF 查看（唯一的写入是把星级评分保存到 XMP 附件）。
- 替代 QuickLook 自带插件处理非照片格式。
