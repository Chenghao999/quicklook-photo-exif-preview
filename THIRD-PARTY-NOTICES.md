# 第三方组件与许可说明

本仓库自身的代码以 GNU General Public License v3.0（GPL-3.0）发布（见 `LICENSE`）。发布包（`.qlplugin`）中随附或依赖以下第三方组件，
它们各自遵循原有许可：

| 组件 | 用途 | 许可 | 说明 |
| --- | --- | --- | --- |
| [QuickLook](https://github.com/QL-Win/QuickLook) / QuickLook.Common 4.6.0 | 宿主程序与插件接口（`IViewer`） | MIT（QuickLook.Common NuGet 包）/ GPL-3.0（QuickLook 主程序） | 本插件只编译期引用 `QuickLook.Common`，不随包分发；运行时装在 QuickLook 4.6.0 上测试 |
| [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) 2.8.1 | EXIF / GPS / MakerNote / HEIF 元数据读取 | Apache-2.0 | 随包分发托管库 |
| [XmpCore](https://github.com/drewnoakes/xmp-core-dotnet) 6.1.10.1 | MetadataExtractor 的 XMP 依赖 | BSD-3-Clause | 随包分发托管库 |
| [Sdcb.LibRaw](https://github.com/sdcb/Sdcb.LibRaw) 0.21.1.7 | .NET 侧的 LibRaw 封装 | MIT | 随包分发托管库 |
| [LibRaw](https://www.libraw.org/) 0.21.1（`Sdcb.LibRaw.runtime.win64`） | RAW 解码（缩略图、半尺寸传感器解码） | LGPL-2.1-only 或 CDDL-1.0（二选一） | 以独立 DLL 形式动态链接（`libraw/libraw.dll`，源自 `raw_r.dll`），附 `jpeg8.dll`、`lcms2.dll`、`zlib1.dll` |
| [libheif](https://github.com/strukturag/libheif) / [libde265](https://github.com/strukturag/libde265) / [dav1d](https://code.videolan.org/videolan/dav1d)（取自 `FileOnQ.Imaging.Heif` 1.0.1 的 win-x64 原生文件） | HEIC / HEIF / AVIF 解码 | libheif LGPL-3.0-or-later；libde265 LGPL-3.0-or-later；dav1d BSD-2-Clause | 以独立 DLL 形式动态链接（`libheif/libheif.dll`、`libde265.dll`、`dav1d.dll`） |
| .NET Standard 支持库（`netstandard.dll`、`System.Memory`、`System.Text.Encoding.CodePages` 等） | .NET Framework 4.6.2 运行 netstandard2.0 库所需 | MIT | 随包分发托管库 |
| [GeoNames](https://www.geonames.org/) 地名数据（`cities500`、`admin1CodesASCII.txt`、`countryInfo.txt`） | 离线逆地理编码（GPS 坐标 → 英文城市 / 省州 / 国家） | CC BY 4.0 | 由 `tools/geonames/build_geo_data.py` 预处理为紧凑二进制，内嵌在 `PhotoExifPreview.Core.dll` 中；数据 © GeoNames |
| [Natural Earth](https://www.naturalearthdata.com/) 1:50m Admin 0 countries | 无城市时按国界栅格回退国家名 | Public domain | 预处理为 0.25° 国家栅格并内嵌 |

## 说明

- `libraw/libraw.dll` 与 `libheif/libheif.dll`（及 `libde265.dll`、`dav1d.dll`）为动态加载的独立原生库，插件与它们之间的
  链接方式满足 LGPL 对“允许用户替换库文件”的要求：替换同名 DLL（保持导出接口兼容）即可生效。
- `libraw` 运行库依赖 Microsoft Visual C++ 2015–2022 x64 运行库（`vcruntime140.dll` / `msvcp140.dll`），
  通常已随系统或其他软件安装；若缺失，插件会回退到内嵌 JPEG 预览并在面板中提示。
- LibRaw 的完整源码可从 <https://www.libraw.org/download> 获取；libheif 的完整源码可从
  <https://github.com/strukturag/libheif> 获取；`Sdcb.LibRaw.runtime.win64` 与 `FileOnQ.Imaging.Heif`
  的二进制构建信息见各自 NuGet 包说明。
- 本项目的 RAW 预览分层策略参考了 [hety0211/lumen-raw](https://github.com/hety0211/lumen-raw) 的实现思路
  （未复制其代码；lumen-raw 为独立项目）。
