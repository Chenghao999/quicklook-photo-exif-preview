using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Jpeg;
using MetadataExtractor.Formats.Png;
using MDirectory = MetadataExtractor.Directory;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Reads EXIF / GPS / maker-note metadata with MetadataExtractor and turns it into the
    /// display model used by the preview panel.
    /// </summary>
    public static class ExifReader
    {
        // Tags used directly (ExifDirectoryBase constants that existed in older MetadataExtractor releases
        // are referenced numerically to keep this file compatible across 2.x versions).
        private const int TagImageDescription = 0x010E;
        private const int TagMake = 0x010F;
        private const int TagModel = 0x0110;
        private const int TagOrientation = 0x0112;
        private const int TagSoftware = 0x0131;
        private const int TagDateTime = 0x0132;
        private const int TagArtist = 0x013B;
        private const int TagCopyright = 0x8298;
        private const int TagCompression = 0x0103;
        private const int TagBitsPerSample = 0x0102;

        private const int TagExposureTime = 0x829A;
        private const int TagFNumber = 0x829D;
        private const int TagExposureProgram = 0x8822;
        private const int TagIsoEquivalent = 0x8827;
        private const int TagSensitivityType = 0x8830;
        private const int TagDateTimeOriginal = 0x9003;
        private const int TagDateTimeDigitized = 0x9004;
        private const int TagExifVersion = 0x9000;
        private const int TagTimeZoneOriginal = 0x9011;
        private const int TagShutterSpeedValue = 0x9201;
        private const int TagApertureValue = 0x9202;
        private const int TagBrightnessValue = 0x9203;
        private const int TagExposureBiasValue = 0x9204;
        private const int TagMaxApertureValue = 0x9205;
        private const int TagMeteringMode = 0x9207;
        private const int TagLightSource = 0x9208;
        private const int TagFlash = 0x9209;
        private const int TagFocalLength = 0x920A;
        private const int TagSubSecOriginal = 0x9291;
        private const int TagSubSecDigitized = 0x9292;
        private const int TagColorSpace = 0xA001;
        private const int TagExifImageWidth = 0xA002;
        private const int TagExifImageHeight = 0xA003;
        private const int TagCustomRendered = 0xA401;
        private const int TagExposureMode = 0xA402;
        private const int TagWhiteBalanceMode = 0xA403;
        private const int TagDigitalZoomRatio = 0xA404;
        private const int TagFocalLength35 = 0xA405;
        private const int TagSceneCaptureType = 0xA406;
        private const int TagContrast = 0xA408;
        private const int TagSaturation = 0xA409;
        private const int TagSharpness = 0xA40A;
        private const int TagCameraOwnerName = 0xA430;
        private const int TagBodySerialNumber = 0xA431;
        private const int TagLensSpecification = 0xA432;
        private const int TagLensMake = 0xA433;
        private const int TagLensModel = 0xA434;
        private const int TagLensSerialNumber = 0xA435;
        private const int TagSonyRawFileType = 0x7000; // in the SubIFD of Sony ARW files

        static ExifReader()
        {
            try
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            }
            catch
            {
                // The provider is already registered or not needed (.NET Framework).
            }
        }

        public static PhotoMetadata Read(string path)
        {
            var meta = new PhotoMetadata
            {
                FilePath = path,
                FileName = Path.GetFileName(path),
            };

            var kind = PhotoFormats.GetKind(path);
            meta.IsRaw = kind == PhotoKind.Raw;
            meta.FormatLabel = PhotoFormats.DescribeKind(kind, path);

            try
            {
                var info = new FileInfo(path);
                if (info.Exists)
                    meta.FileSizeDisplay = FormatFileSize(info.Length);
            }
            catch
            {
                // Ignore file system errors; QuickLook already checked the file exists.
            }

            IReadOnlyList<MDirectory> directories;
            try
            {
                directories = ImageMetadataReader.ReadMetadata(path);
            }
            catch (Exception ex)
            {
                meta.Error = ex.Message;
                return meta;
            }

            try
            {
                Populate(meta, directories, kind);
            }
            catch (Exception ex)
            {
                meta.Error = ex.Message;
            }

            return meta;
        }

        private static void Populate(PhotoMetadata meta, IReadOnlyList<MDirectory> dirs, PhotoKind kind)
        {
            var ifd0 = dirs.OfType<ExifIfd0Directory>().FirstOrDefault();
            var subIfds = dirs.OfType<ExifSubIfdDirectory>().ToList();
            var gps = dirs.OfType<GpsDirectory>().FirstOrDefault();
            var jpeg = dirs.OfType<JpegDirectory>().FirstOrDefault();
            var png = dirs.OfType<PngDirectory>().FirstOrDefault();

            // --- basic identity --------------------------------------------------------------
            var makeRaw = Str(ifd0, TagMake);
            var model = Str(ifd0, TagModel);
            meta.Make = NormalizeMake(makeRaw);
            meta.Model = model;
            meta.CameraDisplay = Combine(meta.Make, model);
            if (string.IsNullOrEmpty(meta.Make) && !string.IsNullOrEmpty(model))
                meta.CameraDisplay = model;

            var lensModel = FirstSub(subIfds, TagLensModel);
            var lensMake = FirstSub(subIfds, TagLensMake);
            if (string.IsNullOrEmpty(lensMake))
                lensMake = FirstSonyString(dirs, "Lens ID", true);
            if (IsMeaninglessLensId(lensMake))
                lensMake = null;
            meta.LensMake = lensMake;
            meta.LensDisplay = lensModel;
            if (string.IsNullOrEmpty(meta.LensDisplay))
            {
                var spec = FirstSub(subIfds, TagLensSpecification);
                if (!string.IsNullOrEmpty(spec) && !spec.StartsWith("["))
                    meta.LensDisplay = spec;
            }

            var software = Str(ifd0, TagSoftware);
            meta.Software = software;
            meta.ColorSpace = FirstSub(subIfds, TagColorSpace);

            // --- orientation & dimensions ------------------------------------------------------
            var orientation = Int(ifd0, TagOrientation);
            if (orientation.HasValue && orientation.Value >= 1 && orientation.Value <= 8)
                meta.Orientation = orientation.Value;

            var width = FirstSubInt(subIfds, TagExifImageWidth);
            var height = FirstSubInt(subIfds, TagExifImageHeight);
            if ((!width.HasValue || !height.HasValue || width.Value <= 0 || height.Value <= 0))
            {
                // Non-EXIF formats (JPEG SOF, PNG IHDR, ...).
                width = Int(jpeg, JpegDirectory.TagImageWidth) ?? Int(png, PngDirectory.TagImageWidth);
                height = Int(jpeg, JpegDirectory.TagImageHeight) ?? Int(png, PngDirectory.TagImageHeight);
            }
            if ((!width.HasValue || !height.HasValue || width.Value <= 0 || height.Value <= 0) && meta.IsRaw)
            {
                // Last resort for RAW: the sensor grid size in the SubIFD.
                width = FirstSubInt(subIfds, 0x0100);
                height = FirstSubInt(subIfds, 0x0101);
            }
            if (width.HasValue && height.HasValue && width.Value > 0 && height.Value > 0)
            {
                meta.Width = width.Value;
                meta.Height = height.Value;
            }

            // 14-bit etc. (SubIFD BitsPerSample on ARW; IFD0/JPEG precision elsewhere)
            var bits = FirstSubInt(subIfds, TagBitsPerSample) ?? Int(ifd0, TagBitsPerSample);
            if (bits.HasValue && bits.Value > 0 && bits.Value <= 64)
                meta.BitsPerSample = bits.Value;

            // Sony RAW compression flavour (Lossless Compressed RAW 2, Compressed RAW 2, ...)
            string sonyRawType = null;
            int? sonyRawValue = FirstSubInt(subIfds, TagSonyRawFileType);
            if (sonyRawValue.HasValue)
                sonyRawType = DescribeSonyRawFileType(sonyRawValue.Value);
            var rawInfoParts = new List<string>();
            if (meta.IsRaw && meta.BitsPerSample.HasValue)
                rawInfoParts.Add(meta.BitsPerSample.Value + "-bit");
            if (!string.IsNullOrEmpty(sonyRawType))
                rawInfoParts.Add(sonyRawType);
            meta.RawInfo = rawInfoParts.Count > 0 ? string.Join(" · ", rawInfoParts) : null;

            // --- shooting parameters -----------------------------------------------------------
            var exposure = FirstSubDouble(subIfds, TagExposureTime);
            var fNumber = FirstSubDouble(subIfds, TagFNumber);
            var iso = FirstSubInt(subIfds, TagIsoEquivalent);
            var focal = FirstSubDouble(subIfds, TagFocalLength);
            var focal35 = FirstSubDouble(subIfds, TagFocalLength35);
            var ev = FirstSubDouble(subIfds, TagExposureBiasValue);

            meta.Shutter = exposure.HasValue && exposure.Value > 0 ? FormatShutter(exposure.Value) : null;
            meta.Aperture = fNumber.HasValue && fNumber.Value > 0 ? "f/" + Num(fNumber.Value) : null;
            meta.Iso = iso.HasValue && iso.Value > 0 ? "ISO " + iso.Value.ToString(CultureInfo.InvariantCulture) : null;
            meta.Focal = focal.HasValue && focal.Value > 0 ? Num(focal.Value) + " mm" : null;
            meta.Focal35 = focal35.HasValue && focal35.Value > 0 ? Num(focal35.Value) + " mm" : null;
            meta.ExposureComp = ev.HasValue ? FormatEv(ev.Value) : null;

            var dateOriginal = FormatExifDate(FirstSub(subIfds, TagDateTimeOriginal), FirstSub(subIfds, TagSubSecOriginal));
            var dateDigitized = FormatExifDate(FirstSub(subIfds, TagDateTimeDigitized), FirstSub(subIfds, TagSubSecDigitized));
            var dateModified = FormatExifDate(Str(ifd0, TagDateTime), null);
            var tz = FirstSub(subIfds, TagTimeZoneOriginal);
            meta.DateTimeDisplay = dateOriginal ?? dateDigitized ?? dateModified;
            if (dateOriginal != null && !string.IsNullOrEmpty(tz))
                meta.DateTimeDisplay = dateOriginal + "  (UTC" + tz + ")";

            // --- GPS ---------------------------------------------------------------------------
            if (gps != null)
            {
                try
                {
                    var location = gps.GetGeoLocation();
                    if (location != null && !location.IsZero)
                    {
                        meta.HasGps = true;
                        meta.Latitude = location.Latitude;
                        meta.Longitude = location.Longitude;
                    }
                    var altitudeDescription = gps.GetDescription(GpsDirectory.TagAltitude);
                    if (!string.IsNullOrEmpty(altitudeDescription) &&
                        !altitudeDescription.Trim().Equals("Not Defined", StringComparison.OrdinalIgnoreCase))
                    {
                        if (gps.TryGetDouble(GpsDirectory.TagAltitude, out double altitude))
                            meta.Altitude = altitude;
                    }
                }
                catch
                {
                    // Malformed GPS block: ignore.
                }
            }

            // --- curated sections ----------------------------------------------------------------
            var sections = new List<InfoSection>();

            var shooting = new InfoSection("拍摄参数");
            Add(shooting, "快门速度", meta.Shutter);
            Add(shooting, "光圈", meta.Aperture);
            Add(shooting, "ISO", meta.Iso);
            Add(shooting, "曝光补偿", meta.ExposureComp);
            Add(shooting, "曝光程序", FirstSubEnum(subIfds, TagExposureProgram, ExposureProgramNames));
            Add(shooting, "曝光模式", FirstSubEnum(subIfds, TagExposureMode, ExposureModeNames));
            Add(shooting, "测光模式", FirstSubEnum(subIfds, TagMeteringMode, MeteringModeNames));
            Add(shooting, "闪光灯", FirstSubEnum(subIfds, TagFlash, FlashNames));
            Add(shooting, "白平衡", FirstSubEnum(subIfds, TagWhiteBalanceMode, WhiteBalanceNames) ?? FirstSubEnum(subIfds, TagLightSource, LightSourceNames));
            Add(shooting, "焦距", meta.Focal);
            Add(shooting, "35mm 等效焦距", meta.Focal35);
            var maxAperture = FirstSubDouble(subIfds, TagMaxApertureValue);
            if (maxAperture.HasValue && maxAperture.Value > 0)
                Add(shooting, "最大光圈", "f/" + Num(maxAperture.Value));
            var brightness = FirstSubDouble(subIfds, TagBrightnessValue);
            if (brightness.HasValue)
                Add(shooting, "亮度值 (APEX)", Num(brightness.Value));
            var shutterApex = FirstSubDouble(subIfds, TagShutterSpeedValue);
            if (shutterApex.HasValue)
                Add(shooting, "快门速度值 (APEX)", Num(shutterApex.Value));
            var apertureApex = FirstSubDouble(subIfds, TagApertureValue);
            if (apertureApex.HasValue)
                Add(shooting, "光圈值 (APEX)", Num(apertureApex.Value));
            var zoom = FirstSubDouble(subIfds, TagDigitalZoomRatio);
            if (zoom.HasValue && zoom.Value > 0 && Math.Abs(zoom.Value - 1.0) > 0.001)
                Add(shooting, "数字变焦", Num(zoom.Value) + "×");
            Add(shooting, "场景拍摄类型", FirstSubEnum(subIfds, TagSceneCaptureType, SceneCaptureTypeNames));
            Add(shooting, "自定义处理", FirstSubEnum(subIfds, TagCustomRendered, CustomRenderedNames));
            Add(shooting, "对比度", FirstSubEnum(subIfds, TagContrast, ToneNames));
            Add(shooting, "饱和度", FirstSubEnum(subIfds, TagSaturation, ToneNames));
            Add(shooting, "锐度", FirstSubEnum(subIfds, TagSharpness, ToneNames));
            AddSection(sections, shooting);

            var gear = new InfoSection("器材");
            Add(gear, "相机", meta.CameraDisplay);
            Add(gear, "制造商", makeRaw);
            Add(gear, "镜头", meta.LensDisplay);
            Add(gear, "镜头制造商", meta.LensMake);
            Add(gear, "镜头规格", FirstSub(subIfds, TagLensSpecification));
            Add(gear, "镜头序列号", FirstSub(subIfds, TagLensSerialNumber));
            Add(gear, "机身序列号", FirstSub(subIfds, TagBodySerialNumber));
            Add(gear, "相机所有者", FirstSub(subIfds, TagCameraOwnerName));
            AddSection(sections, gear);

            var image = new InfoSection("图像与文件");
            Add(image, "图像尺寸", meta.DimensionsDisplay);
            if (meta.BitsPerSample.HasValue)
                Add(image, "位深", meta.BitsPerSample.Value + " bit");
            Add(image, "RAW 压缩格式", sonyRawType);
            Add(image, "色彩空间", FirstSubEnum(subIfds, TagColorSpace, ColorSpaceNames) ?? meta.ColorSpace);
            if (meta.Orientation != 1)
                Add(image, "方向", "EXIF Orientation " + meta.Orientation);
            Add(image, "软件 / 固件", meta.Software);
            Add(image, "文件格式", meta.FormatLabel);
            Add(image, "文件大小", meta.FileSizeDisplay);
            Add(image, "EXIF 版本", FirstSub(subIfds, TagExifVersion));
            AddSection(sections, image);

            var time = new InfoSection("时间");
            Add(time, "拍摄时间", dateOriginal);
            if (dateDigitized != null && dateDigitized != dateOriginal)
                Add(time, "数字化时间", dateDigitized);
            if (dateModified != null && dateModified != dateOriginal)
                Add(time, "文件修改时间", dateModified);
            Add(time, "时区", tz);
            AddSection(sections, time);

            if (meta.HasGps)
            {
                var location = new InfoSection("位置");
                if (meta.Latitude.HasValue && meta.Longitude.HasValue)
                {
                    Add(location, "纬度", FormatCoordinate(meta.Latitude.Value, true));
                    Add(location, "经度", FormatCoordinate(meta.Longitude.Value, false));
                }
                if (meta.Altitude.HasValue)
                    Add(location, "海拔", Num(meta.Altitude.Value) + " m");
                AddSection(sections, location);
            }

            var credits = new InfoSection("作者与版权");
            Add(credits, "作者", Str(ifd0, TagArtist));
            Add(credits, "版权", CleanText(Str(ifd0, TagCopyright)));
            Add(credits, "图像描述", CleanText(Str(ifd0, TagImageDescription)));
            Add(credits, "用户注释", CleanUserComment(FirstSub(subIfds, 0x9286)));
            AddSection(sections, credits);

            meta.Sections = sections;

            // --- every tag MetadataExtractor found ------------------------------------------------
            var all = new List<InfoSection>();
            int tagCount = 0;
            foreach (var directory in dirs)
            {
                if (directory == null || directory.Tags.Count == 0)
                    continue;

                var section = new InfoSection(directory.Name);
                foreach (var tag in directory.Tags)
                {
                    var value = CleanText(tag.Description);
                    if (string.IsNullOrEmpty(value))
                        continue;
                    if (value.Length > 180)
                        value = value.Substring(0, 177) + "…";
                    section.Items.Add(new InfoItem(tag.Name ?? ("0x" + tag.Type.ToString("X4")), value));
                    tagCount++;
                }

                if (section.Items.Count > 0)
                    all.Add(section);
            }
            meta.AllSections = all;
            meta.AllTagCount = tagCount;
        }

        // ------------------------------------------------------------------------------------
        // helpers
        // ------------------------------------------------------------------------------------

        private static string Str(MDirectory dir, int tag)
        {
            if (dir == null || !dir.ContainsTag(tag))
                return null;
            try
            {
                // GetDescription applies MetadataExtractor's tag descriptors (dates, rationals,
                // enum names, lens spec, EXIF version, ...), which is what we want for display.
                var value = (dir.GetDescription(tag) ?? string.Empty).Trim();
                return value.Length == 0 ? null : value;
            }
            catch
            {
                return null;
            }
        }

        private static string FirstSubEnum(List<ExifSubIfdDirectory> dirs, int tag, Dictionary<int, string> names)
        {
            foreach (var dir in dirs)
            {
                var value = Int(dir, tag);
                if (value.HasValue)
                {
                    string localized;
                    if (names.TryGetValue(value.Value, out localized))
                        return localized;
                    var description = Str(dir, tag);
                    if (description != null)
                        return description;
                }
            }
            return null;
        }

        private static readonly Dictionary<int, string> ExposureProgramNames = new Dictionary<int, string>
        {
            { 0, "未定义" }, { 1, "手动 (M)" }, { 2, "程序自动 (P)" }, { 3, "光圈优先 (A)" }, { 4, "快门优先 (S)" },
            { 5, "创意程序" }, { 6, "运动模式" }, { 7, "人像模式" }, { 8, "风景模式" }, { 9, "B 门" },
        };

        private static readonly Dictionary<int, string> ExposureModeNames = new Dictionary<int, string>
        {
            { 0, "自动曝光" }, { 1, "手动曝光" }, { 2, "自动包围曝光" },
        };

        private static readonly Dictionary<int, string> MeteringModeNames = new Dictionary<int, string>
        {
            { 0, "未知" }, { 1, "平均测光" }, { 2, "中央重点平均测光" }, { 3, "点测光" }, { 4, "多点测光" },
            { 5, "多重测光（评价测光）" }, { 6, "局部测光" }, { 255, "其他" },
        };

        private static readonly Dictionary<int, string> FlashNames = new Dictionary<int, string>
        {
            { 0, "未闪光" }, { 1, "已闪光" }, { 5, "已闪光，未检测到回光" }, { 7, "已闪光，检测到回光" },
            { 8, "强制闪光（未闪光）" }, { 9, "强制闪光" }, { 13, "强制闪光，未检测到回光" }, { 15, "强制闪光，检测到回光" },
            { 16, "关闭（未闪光）" }, { 20, "关闭（未闪光）" }, { 24, "自动（未闪光）" }, { 25, "自动闪光" },
            { 29, "自动闪光，未检测到回光" }, { 31, "自动闪光，检测到回光" }, { 32, "无闪光功能" },
        };

        private static readonly Dictionary<int, string> WhiteBalanceNames = new Dictionary<int, string>
        {
            { 0, "自动白平衡" }, { 1, "手动白平衡" },
        };

        private static readonly Dictionary<int, string> LightSourceNames = new Dictionary<int, string>
        {
            { 0, "未知" }, { 1, "日光" }, { 2, "荧光灯" }, { 3, "钨丝灯" }, { 4, "闪光灯" }, { 9, "晴天" },
            { 10, "阴天" }, { 11, "阴影" }, { 12, "日光色荧光灯" }, { 13, "日白荧光灯" }, { 14, "冷白荧光灯" },
            { 15, "白荧光灯" }, { 17, "标准光 A" }, { 18, "标准光 B" }, { 19, "标准光 C" }, { 20, "D55" },
            { 21, "D65" }, { 22, "D75" }, { 23, "D50" }, { 24, "ISO 影棚钨丝灯" }, { 255, "其他" },
        };

        private static readonly Dictionary<int, string> SceneCaptureTypeNames = new Dictionary<int, string>
        {
            { 0, "标准" }, { 1, "风景" }, { 2, "人像" }, { 3, "夜景" },
        };

        private static readonly Dictionary<int, string> CustomRenderedNames = new Dictionary<int, string>
        {
            { 0, "正常处理" }, { 1, "自定义处理" },
        };

        private static readonly Dictionary<int, string> ToneNames = new Dictionary<int, string>
        {
            { 0, "标准" }, { 1, "低 / 柔和" }, { 2, "高 / 强烈" },
        };

        private static readonly Dictionary<int, string> ColorSpaceNames = new Dictionary<int, string>
        {
            { 1, "sRGB" }, { 2, "Adobe RGB" }, { 65535, "未校准" },
        };

        private static string CleanUserComment(string value)
        {
            var cleaned = CleanText(value);
            if (cleaned == null)
                return null;
            // Unset EXIF UserComment areas are often all zeros / spaces.
            bool onlyZeroAndSeparators = true;
            foreach (char c in cleaned)
            {
                if (c != '0' && c != ' ' && c != '\0')
                {
                    onlyZeroAndSeparators = false;
                    break;
                }
            }
            return onlyZeroAndSeparators ? null : cleaned;
        }

        private static string FirstSub(List<ExifSubIfdDirectory> dirs, int tag)
        {
            foreach (var dir in dirs)
            {
                var value = Str(dir, tag);
                if (value != null)
                    return value;
            }
            return null;
        }

        private static int? Int(MDirectory dir, int tag)
        {
            if (dir == null || !dir.ContainsTag(tag))
                return null;
            try
            {
                if (dir.TryGetInt32(tag, out int value))
                    return value;
            }
            catch
            {
                // Not numeric.
            }
            return null;
        }

        private static int? FirstSubInt(List<ExifSubIfdDirectory> dirs, int tag)
        {
            foreach (var dir in dirs)
            {
                var value = Int(dir, tag);
                if (value.HasValue)
                    return value;
            }
            return null;
        }

        private static double? Dbl(MDirectory dir, int tag)
        {
            if (dir == null || !dir.ContainsTag(tag))
                return null;
            try
            {
                if (dir.TryGetDouble(tag, out double value) && !double.IsNaN(value) && !double.IsInfinity(value))
                    return value;
            }
            catch
            {
                // Not numeric.
            }
            return null;
        }

        private static double? FirstSubDouble(List<ExifSubIfdDirectory> dirs, int tag)
        {
            foreach (var dir in dirs)
            {
                var value = Dbl(dir, tag);
                if (value.HasValue)
                    return value;
            }
            return null;
        }

        private static string FirstSonyString(IReadOnlyList<MDirectory> dirs, string tagName, bool skipNumeric)
        {
            foreach (var dir in dirs)
            {
                if (dir == null || dir.Name == null || dir.Name.IndexOf("Sony", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                foreach (var tag in dir.Tags)
                {
                    if (tag.Name == tagName && !string.IsNullOrEmpty(tag.Description))
                    {
                        var value = tag.Description.Trim();
                        if (skipNumeric && IsAllDigits(value))
                            continue;
                        return value;
                    }
                }
            }
            return null;
        }

        private static bool IsAllDigits(string value)
        {
            if (string.IsNullOrEmpty(value))
                return false;
            for (int i = 0; i < value.Length; i++)
                if (!char.IsDigit(value[i]))
                    return false;
            return true;
        }

        private static bool IsMeaninglessLensId(string value)
        {
            return string.IsNullOrEmpty(value) || IsAllDigits(value) || value.Equals("Unknown", StringComparison.OrdinalIgnoreCase);
        }

        private static void Add(InfoSection section, string label, string value)
        {
            if (string.IsNullOrEmpty(value))
                return;
            section.Items.Add(new InfoItem(label, value));
        }

        private static void AddSection(List<InfoSection> sections, InfoSection section)
        {
            if (section.Items.Count > 0)
                sections.Add(section);
        }

        private static string NormalizeMake(string make)
        {
            if (string.IsNullOrEmpty(make))
                return null;
            var trimmed = make.Trim();
            switch (trimmed.ToUpperInvariant())
            {
                case "SONY": return "Sony";
                case "CANON": return "Canon";
                case "NIKON": case "NIKON CORPORATION": return "Nikon";
                case "FUJIFILM": return "Fujifilm";
                case "OLYMPUS CORPORATION": case "OLYMPUS IMAGING CORP.": case "OM DIGITAL SOLUTIONS": return "OM System";
                case "PANASONIC": return "Panasonic";
                case "PENTAX CORPORATION": case "RICOH IMAGING COMPANY, LTD.": return trimmed;
                case "SIGMA": return "Sigma";
                case "LEICA CAMERA AG": return "Leica";
                case "HASSELBLAD": return "Hasselblad";
                default: return trimmed;
            }
        }

        private static string Combine(string make, string model)
        {
            if (string.IsNullOrEmpty(make))
                return model;
            if (string.IsNullOrEmpty(model))
                return make;
            if (model.StartsWith(make, StringComparison.OrdinalIgnoreCase))
                return model;
            return make + " " + model;
        }

        private static string DescribeSonyRawFileType(int value)
        {
            switch (value)
            {
                case 0: return "Sony Uncompressed 14-bit RAW";
                case 1: return "Sony Uncompressed 12-bit RAW";
                case 2: return "Sony Compressed RAW";
                case 3: return "Sony Lossless Compressed RAW";
                case 4: return "Sony Lossless Compressed RAW 2";
                case 6: return "Sony Compressed RAW 2";
                default: return null;
            }
        }

        private static string FormatShutter(double seconds)
        {
            if (seconds >= 1.0)
                return Num(seconds) + " s";
            double reciprocal = 1.0 / seconds;
            double rounded = Math.Round(reciprocal, MidpointRounding.AwayFromZero);
            if (rounded < 1.0)
                rounded = 1.0;
            return "1/" + rounded.ToString("0", CultureInfo.InvariantCulture) + " s";
        }

        private static string FormatEv(double ev)
        {
            if (Math.Abs(ev) < 0.005)
                return "0 EV";
            return (ev > 0 ? "+" : string.Empty) + Num(ev) + " EV";
        }

        private static string Num(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string FormatExifDate(string value, string subSeconds)
        {
            if (string.IsNullOrEmpty(value))
                return null;
            var text = value.Trim();
            if (text.Length >= 19 && text[4] == ':' && text[7] == ':')
                text = text.Substring(0, 4) + "-" + text.Substring(5, 2) + "-" + text.Substring(8, 2) + text.Substring(10);
            else if (text.Length >= 10 && text[4] == ':' && text[7] == ':')
                text = text.Substring(0, 4) + "-" + text.Substring(5, 2) + "-" + text.Substring(8);
            if (!string.IsNullOrEmpty(subSeconds))
            {
                var sub = subSeconds.Trim().TrimStart('.');
                if (sub.Length > 0 && IsAllDigits(sub))
                    text += "." + sub;
            }
            return text;
        }

        private static string FormatCoordinate(double value, bool latitude)
        {
            char hemisphere = latitude ? (value >= 0 ? 'N' : 'S') : (value >= 0 ? 'E' : 'W');
            return Math.Abs(value).ToString("0.000000", CultureInfo.InvariantCulture) + "° " + hemisphere;
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024)
                return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            if (bytes < 1024 * 1024)
                return (bytes / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
            if (bytes < 1024L * 1024 * 1024)
                return (bytes / (1024.0 * 1024)).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.##", CultureInfo.InvariantCulture) + " GB";
        }

        private static string CleanText(string value)
        {
            if (string.IsNullOrEmpty(value))
                return null;
            var builder = new StringBuilder(value.Length);
            bool lastSpace = false;
            foreach (char c in value)
            {
                if (char.IsControl(c) || c == '\r' || c == '\n' || c == '\t')
                {
                    if (!lastSpace)
                    {
                        builder.Append(' ');
                        lastSpace = true;
                    }
                }
                else
                {
                    builder.Append(c);
                    lastSpace = c == ' ';
                }
            }
            var result = builder.ToString().Trim();
            return result.Length == 0 ? null : result;
        }
    }
}
