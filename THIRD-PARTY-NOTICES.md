# 第三方组件与许可说明

本仓库自身的代码以 GNU General Public License v3.0（GPL-3.0）发布（见 `LICENSE`）。发布包（`.qlplugin`）中随附或依赖以下第三方组件，
它们各自遵循原有许可：

| 组件 | 用途 | 许可 | 说明 |
| --- | --- | --- | --- |
| [QuickLook](https://github.com/QL-Win/QuickLook) / QuickLook.Common 4.6.0 | 宿主程序与插件接口（`IViewer`） | MIT（QuickLook.Common NuGet 包）/ GPL-3.0（QuickLook 主程序） | 本插件只编译期引用 `QuickLook.Common`，不随包分发；运行时装在 QuickLook 4.6.0 上测试 |
| [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) 2.8.1 | EXIF / GPS / MakerNote / HEIF 元数据读取 | Apache-2.0 | 随包分发托管库 |
| [XmpCore](https://github.com/drewnoakes/xmp-core-dotnet) 6.1.10.1 | MetadataExtractor 的 XMP 依赖 | BSD-3-Clause | 随包分发托管库 |
| [LibRaw](https://www.libraw.org/) 0.23.0-Snapshot202611（官方源码 <https://github.com/LibRaw/LibRaw>，commit `a9a14b1970d1`） | 桥接库 `libraw23/raw23_bridge.dll` 内静态链接的 LibRaw 202611 快照：通用 RAW 缩略图提取与半尺寸传感器解码，以及 Sony ARW6（Alpha 7 V 压缩 RAW 2 / HQ）与 Nikon 高效率 / 高效率★ NEF 的传感器解码（已取代原先第三方的 LibRaw 0.21.1 / Sdcb.LibRaw 运行库，无 jpeg/lcms2/zlib 外部依赖） | LGPL-2.1-only 或 CDDL-1.0（二选一） | 由本仓库 `tools/raw23/raw23_bridge.cpp` + `.github/workflows/raw23.yml` 在 GitHub Actions `windows-latest`（MSVC x64）自行构建，不含第三方预编译二进制；许可文件 `COPYRIGHT`、`LICENSE.LGPL`、`LICENSE.CDDL` 与 `BUILD-INFO.txt`（含 SHA-256）随包放在 `libraw23/` |
| [libheif](https://github.com/strukturag/libheif) 1.23.7 / [libde265](https://github.com/strukturag/libde265) 1.1.3 / [dav1d](https://code.videolan.org/videolan/dav1d) 1.6.0 | HEIC / HEIF / AVIF 解码 | libheif LGPL-3.0-or-later；libde265 LGPL-3.0-or-later；dav1d BSD-2-Clause | **由本仓库 `.github/workflows/heif.yml` 从官方源码在 GitHub Actions windows-latest（MSVC x64）自行构建**（dav1d 关闭汇编，libheif 仅内置 libde265/dav1d 编解码器、关闭插件加载）；以独立 DLL 分发于 `libheif/{libheif,libde265,dav1d}.dll`，许可文件与 `BUILD-INFO.txt`（SHA-256）同目录 |
| [QuickLook.Plugin.SphereViewer](https://github.com/McBenac/QuickLook.Plugin.SphereViewer) 1.0.0 | 360° 全景查看逻辑（MediaDetector / SpherePanel / TiltTrack / Log 与 viewer 配置） | MIT | 代码来自 SphereViewer（© McBenac），已并入本插件并调整命名空间、日志与 WebView2 数据目录；原文见 `viewer/` 与 `Sphere/` |
| [Photo Sphere Viewer](https://photo-sphere-viewer.js.org/) 5.15.1 / [three.js](https://threejs.org/) 0.185.1 | 360° 全景与全景视频渲染（`viewer/vendor/`） | MIT | 随包分发未修改的前端库，许可文件在 `viewer/vendor/psv/LICENSE`、`viewer/vendor/three/LICENSE` |
| [ExifTool](https://exiftool.org/) Sony/Minolta LensType 表（`Image::ExifTool::Minolta::minoltaLensTypes` / `Sony::sonyLensTypes`） | `SonyLensIds.cs` 将 Sony 数字 Lens ID 映射为镜头名（241 条） | Perl Artistic License 或 GPL（与 GPL-3.0 兼容） | 仅使用公开的镜头型号 ID 对照数据；ExifTool © Phil Harvey。不随包分发 ExifTool 程序 |
| .NET Standard 支持库（`netstandard.dll`、`System.Memory`、`System.Text.Encoding.CodePages` 等） | .NET Framework 4.6.2 运行 netstandard2.0 库所需 | MIT | 随包分发托管库 |
| [GeoNames](https://www.geonames.org/) 地名数据（`cities500`、`admin1CodesASCII.txt`、`countryInfo.txt`） | 离线逆地理编码（GPS 坐标 → 英文城市 / 省州 / 国家） | CC BY 4.0 | 由 `tools/geonames/build_geo_data.py` 预处理为紧凑二进制，内嵌在 `PhotoPro.Core.dll` 中；数据 © GeoNames |
| [Natural Earth](https://www.naturalearthdata.com/) 1:50m Admin 0 countries | 无城市时按国界栅格回退国家名 | Public domain | 预处理为 0.25° 国家栅格并内嵌 |

## 说明

- `libraw23/raw23_bridge.dll` 与 `libheif/libheif.dll`（及 `libde265.dll`、`dav1d.dll`）为动态加载的独立原生库，插件与它们之间的
  链接方式满足 LGPL 对“允许用户替换库文件”的要求：替换同名 DLL（保持导出接口兼容）即可生效。
- `libraw` 运行库依赖 Microsoft Visual C++ 2015–2022 x64 运行库（`vcruntime140.dll` / `msvcp140.dll`），
  通常已随系统或其他软件安装；若缺失，插件会回退到内嵌 JPEG 预览并在面板中提示。
- LibRaw 的完整源码可从 <https://www.libraw.org/download> 获取；libheif 的完整源码可从
  <https://github.com/strukturag/libheif> 获取；`Sdcb.LibRaw.runtime.win64` 与 `FileOnQ.Imaging.Heif`
  的二进制构建信息见各自 NuGet 包说明。
- 本项目的 RAW 预览分层策略与色彩转换（`camera_to_srgb` 的行归一化方式）参考了 [hety0211/lumen-raw](https://github.com/hety0211/lumen-raw) 的实现思路；
  `libraw23/raw23_bridge.dll` 为本仓库基于官方 LibRaw 202611 快照源码自行构建的桥接库（`tools/raw23/raw23_bridge.cpp`，构建流程见 `.github/workflows/raw23.yml`），
  不使用任何第三方预编译二进制。LibRaw 202611 快照的完整源码可从 <https://github.com/LibRaw/LibRaw> 获取（commit `a9a14b1970d1`）。

## Video Pro / Audio Pro 第三方组件

| 组件 | 用途 | 许可证 | 分发方式 |
| --- | --- | --- | --- |
| [LibVLCSharp](https://github.com/videolan/libvlcsharp) 3.10.2 | .NET 绑定（`LibVLCSharp.dll`, `LibVLCSharp.WPF.dll`） | LGPL-2.1-or-later | NuGet 包 `LibVLCSharp` / `LibVLCSharp.WPF`，随包分发托管库 |
| [LibVLC](https://www.videolan.org/vlc/) 3.0.24（`VideoLAN.LibVLC.Windows`） | 视频 / 音频播放引擎（FFmpeg 级格式覆盖） | LGPL-2.1-or-later（libvlc / libvlccore；捆绑的插件各自沿用 VLC 的 LGPL / GPL 许可） | NuGet 包 `VideoLAN.LibVLC.Windows`，原生文件位于 `libvlc/win-{x64,x86,arm64}/`；以独立 DLL 形式分发，可替换同名文件 |
| [TagLib#](https://github.com/mono/taglib-sharp) 2.3.0（`TagLibSharp`） | 音频标签、封面与内嵌歌词读取（Audio Pro） | LGPL-2.1-only | NuGet 包 `TagLibSharp`，随包分发 `TagLibSharp.dll` |
| [QuickLook.MediaInfo](https://github.com/QL-Win/QuickLook.MediaInfo) 26.5.0 | MediaInfoLib P/Invoke 封装（`QuickLook.MediaInfo.dll`, `runtimes/win-*/native/MediaInfo.dll`） | 封装 MIT；[MediaInfoLib](https://mediaarea.net/en/MediaInfo) BSD-2-Clause | NuGet 包 `QuickLook.MediaInfo` 与 `QuickLook.MediaInfo.Native.win-{x64,x86,arm64}`；以独立 DLL 形式分发 |
| [PhotoPro.Core](https://github.com/Chenghao999/quicklook-photo-pro) 的 GeoNames 数据集 | Video Pro 的离线 GPS 地名解析（复用 Photo Pro 的 `Geo/geo-data.bin.gz.part*`） | 本项目 MIT 代码 + GeoNames CC BY 4.0 | 随 Video Pro 包分发 `PhotoPro.Core.dll` 与 `Geo/` 数据分片 |
