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
using MetadataExtractor.Formats.Xmp;
using XmpCore;
using XmpCore.Options;
using MDirectory = MetadataExtractor.Directory;
using L = PhotoExifPreview.Core.Localized;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Reads EXIF / GPS / maker-note metadata with MetadataExtractor and turns it into the
    /// display model used by the preview panel. Section titles, labels and enumerated values are
    /// emitted in Chinese or English depending on <see cref="UiLanguage"/>.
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
        private const int TagBitsPerSample = 0x0102;

        private const int TagExposureTime = 0x829A;
        private const int TagFNumber = 0x829D;
        private const int TagExposureProgram = 0x8822;
        private const int TagIsoEquivalent = 0x8827;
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
        private const int TagInteropIndex = 0x0001; // in the Interoperability IFD
        private const int TagColorSpace = 0xA001;
        private const int TagExifImageWidth = 0xA002;
        private const int TagExifImageHeight = 0xA003;
        private const int TagCustomRendered = 0xA401;
        private const int TagExposureMode = 0xA402;
        private const int TagWhiteBalanceMode = 0xA403;
        private const int TagFocalPlaneXResolution = 0xA20E;
        private const int TagFocalPlaneResolutionUnit = 0xA210;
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

        public static PhotoMetadata Read(string path, UiLanguage language = UiLanguage.Chinese)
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
                // A sidecar .xmp still gives the star rating even when the photo itself cannot be parsed.
                meta.Rating = ReadSidecarRating(meta.FilePath);
                return meta;
            }

            try
            {
                meta.Rating = ReadRating(directories, meta.FilePath);
                Populate(meta, directories, kind, language);
            }
            catch (Exception ex)
            {
                meta.Error = ex.Message;
            }

            return meta;
        }

        private static void Populate(PhotoMetadata meta, IReadOnlyList<MDirectory> dirs, PhotoKind kind, UiLanguage lang)
        {
            var ifd0 = dirs.OfType<ExifIfd0Directory>().FirstOrDefault();
            var exifSubIfds = dirs.OfType<ExifSubIfdDirectory>().Cast<MDirectory>().ToList();
            // Search the Exif IFD first, then IFD0: some in-camera Canon JPEGs (e.g. EOS 7D
            // portrait shots) store LensModel / LensInfo, BodySerialNumber, CameraOwnerName,
            // ExposureMode, WhiteBalance, SceneCaptureType, CustomRendered and the tone tags in
            // IFD0 instead of the Exif IFD.
            var subIfds = new List<MDirectory>(exifSubIfds);
            if (ifd0 != null)
                subIfds.Add(ifd0);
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
                var spec = FirstLensSpecification(subIfds);
                if (!string.IsNullOrEmpty(spec) && !spec.StartsWith("["))
                    meta.LensDisplay = spec;
            }

            var software = Str(ifd0, TagSoftware);
            meta.Software = software;
            meta.ColorSpace = FirstSub(subIfds, TagColorSpace);
            meta.ColorSpaceValue = FirstSubInt(subIfds, TagColorSpace);
            var interop = dirs.OfType<ExifInteropDirectory>().FirstOrDefault();
            var interopText = Str(interop, TagInteropIndex);
            if (!string.IsNullOrEmpty(interopText))
            {
                if (interopText.IndexOf("R98", StringComparison.OrdinalIgnoreCase) >= 0)
                    meta.InteropIndex = "R98";
                else if (interopText.IndexOf("R03", StringComparison.OrdinalIgnoreCase) >= 0)
                    meta.InteropIndex = "R03";
                else if (interopText.IndexOf("R04", StringComparison.OrdinalIgnoreCase) >= 0)
                    meta.InteropIndex = "R04";
                else
                    meta.InteropIndex = interopText;
            }
            meta.ExifColorSpaceAdobeRgb = meta.ColorSpaceValue == 2 ||
                (meta.InteropIndex == "R03" && meta.ColorSpaceValue != 1);
            // Embedded ICC profile (the authoritative colour space of the pixels).
            try
            {
                var iccBytes = IccExtractor.TryExtractFromFile(meta.FilePath, kind);
                var icc = IccProfile.TryParse(iccBytes);
                if (icc != null && !string.IsNullOrEmpty(icc.Description))
                    meta.IccProfile = icc.Description;
            }
            catch
            {
                // ICC extraction is best-effort metadata; never fail EXIF reading because of it.
            }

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
                width = FirstSubInt(exifSubIfds, 0x0100);
                height = FirstSubInt(exifSubIfds, 0x0101);
            }
            if (width.HasValue && height.HasValue && width.Value > 0 && height.Value > 0)
            {
                meta.Width = width.Value;
                meta.Height = height.Value;
            }

            // 14-bit etc. (SubIFD BitsPerSample on ARW; IFD0/JPEG precision elsewhere)
            var bits = FirstSubInt(exifSubIfds, TagBitsPerSample) ?? Int(ifd0, TagBitsPerSample);
            if (bits.HasValue && bits.Value > 0 && bits.Value <= 64)
                meta.BitsPerSample = bits.Value;
            if (meta.IsRaw)
            {
                // Apple ProRAW DNG (and other DNG/ARW files) keep the sensor data in TIFF SubIFDs:
                // IFD0 is only an 8-bit preview, the LinearRaw / CFA SubIFD has the real depth
                // (10-bit per channel for the iPhone, 14-bit for Sony ARW). Prefer that value.
                var rawBits = TiffSubIfdReader.TryGetRawBitsPerSample(meta.FilePath);
                if (rawBits.HasValue && rawBits.Value > 0 && rawBits.Value <= 64)
                    meta.BitsPerSample = rawBits.Value;
            }

            // Sony RAW compression flavour (Lossless Compressed RAW 2, Compressed RAW 2, ...)
            string sonyRawType = null;
            int? sonyRawValue = FirstSubInt(exifSubIfds, TagSonyRawFileType);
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
            // Cameras such as the Canon EOS 7D do not write EXIF FocalLengthIn35mmFormat; derive the
            // 35 mm equivalent from the focal plane pixel density and the EXIF image size instead.
            if ((!focal35.HasValue || focal35.Value <= 0) && focal.HasValue && focal.Value > 0)
                focal35 = EstimateFocalLength35(exifSubIfds, focal.Value);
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

            // Offline reverse geocoding: English place names from the GPS coordinates (the only
            // language in the embedded dataset, shown as-is in every UI language).
            if (meta.HasGps && meta.Latitude.HasValue && meta.Longitude.HasValue)
            {
                try
                {
                    var geocoder = GeoGeocoder.Shared;
                    var place = geocoder != null ? geocoder.Lookup(meta.Latitude.Value, meta.Longitude.Value, lang) : null;
                    if (place != null)
                    {
                        meta.Country = place.Country;
                        meta.Region = place.Region;
                        meta.City = place.City;
                        meta.Suburb = place.Suburb;
                    }
                }
                catch
                {
                    // Geocoding is best-effort: coordinates are still shown without place names.
                }
            }

            // --- curated sections ----------------------------------------------------------------
            var sections = new List<InfoSection>();

            var shooting = new InfoSection(L.Pick(lang, "拍摄参数", "Shooting"));
            Add(shooting, L.Pick(lang, "快门速度", "Shutter speed"), meta.Shutter);
            Add(shooting, L.Pick(lang, "光圈", "Aperture"), meta.Aperture);
            Add(shooting, "ISO", meta.Iso);
            Add(shooting, L.Pick(lang, "曝光补偿", "Exposure compensation"), meta.ExposureComp);
            Add(shooting, L.Pick(lang, "曝光程序", "Exposure program"), FirstSubEnum(subIfds, TagExposureProgram, ExposureProgramNames, lang));
            Add(shooting, L.Pick(lang, "曝光模式", "Exposure mode"), FirstSubEnum(subIfds, TagExposureMode, ExposureModeNames, lang));
            Add(shooting, L.Pick(lang, "测光模式", "Metering mode"), FirstSubEnum(subIfds, TagMeteringMode, MeteringModeNames, lang));
            Add(shooting, L.Pick(lang, "闪光灯", "Flash"), FirstSubEnum(subIfds, TagFlash, FlashNames, lang));
            Add(shooting, L.Pick(lang, "白平衡", "White balance"), FirstSubEnum(subIfds, TagWhiteBalanceMode, WhiteBalanceNames, lang) ?? FirstSubEnum(subIfds, TagLightSource, LightSourceNames, lang));
            Add(shooting, L.Pick(lang, "焦距", "Focal length"), meta.Focal);
            Add(shooting, L.Pick(lang, "35mm 等效焦距", "35mm equivalent"), meta.Focal35);
            var maxAperture = FirstSubDouble(subIfds, TagMaxApertureValue);
            if (maxAperture.HasValue && maxAperture.Value > 0)
                Add(shooting, L.Pick(lang, "最大光圈", "Max aperture"), "f/" + Num(maxAperture.Value));
            var brightness = FirstSubDouble(subIfds, TagBrightnessValue);
            if (brightness.HasValue)
                Add(shooting, L.Pick(lang, "亮度值 (APEX)", "Brightness (APEX)"), Num(brightness.Value));
            var shutterApex = FirstSubDouble(subIfds, TagShutterSpeedValue);
            if (shutterApex.HasValue)
                Add(shooting, L.Pick(lang, "快门速度值 (APEX)", "Shutter speed (APEX)"), Num(shutterApex.Value));
            var apertureApex = FirstSubDouble(subIfds, TagApertureValue);
            if (apertureApex.HasValue)
                Add(shooting, L.Pick(lang, "光圈值 (APEX)", "Aperture (APEX)"), Num(apertureApex.Value));
            var zoom = FirstSubDouble(subIfds, TagDigitalZoomRatio);
            if (zoom.HasValue && zoom.Value > 0 && Math.Abs(zoom.Value - 1.0) > 0.001)
                Add(shooting, L.Pick(lang, "数字变焦", "Digital zoom"), Num(zoom.Value) + "×");
            Add(shooting, L.Pick(lang, "场景拍摄类型", "Scene capture type"), FirstSubEnum(subIfds, TagSceneCaptureType, SceneCaptureTypeNames, lang));
            Add(shooting, L.Pick(lang, "自定义处理", "Custom rendered"), FirstSubEnum(subIfds, TagCustomRendered, CustomRenderedNames, lang));
            Add(shooting, L.Pick(lang, "对比度", "Contrast"), FirstSubEnum(subIfds, TagContrast, ToneNames, lang));
            Add(shooting, L.Pick(lang, "饱和度", "Saturation"), FirstSubEnum(subIfds, TagSaturation, ToneNames, lang));
            Add(shooting, L.Pick(lang, "锐度", "Sharpness"), FirstSubEnum(subIfds, TagSharpness, ToneNames, lang));
            AddSection(sections, shooting);

            var gear = new InfoSection(L.Pick(lang, "器材", "Gear"));
            Add(gear, L.Pick(lang, "相机", "Camera"), meta.CameraDisplay);
            Add(gear, L.Pick(lang, "制造商", "Make"), makeRaw);
            Add(gear, L.Pick(lang, "镜头", "Lens"), meta.LensDisplay);
            Add(gear, L.Pick(lang, "镜头制造商", "Lens make"), meta.LensMake);
            Add(gear, L.Pick(lang, "镜头规格", "Lens specification"), FirstLensSpecification(subIfds));
            Add(gear, L.Pick(lang, "镜头序列号", "Lens serial number"), FirstSub(subIfds, TagLensSerialNumber));
            Add(gear, L.Pick(lang, "机身序列号", "Body serial number"), FirstSub(subIfds, TagBodySerialNumber));
            Add(gear, L.Pick(lang, "相机所有者", "Camera owner"), FirstSub(subIfds, TagCameraOwnerName));
            AddSection(sections, gear);

            var image = new InfoSection(L.Pick(lang, "图像与文件", "Image & file"));
            Add(image, L.Pick(lang, "图像尺寸", "Image size"), meta.DimensionsDisplay);
            if (meta.BitsPerSample.HasValue)
                Add(image, L.Pick(lang, "位深", "Bit depth"), meta.BitsPerSample.Value + " bit");
            Add(image, L.Pick(lang, "RAW 压缩格式", "RAW compression"), sonyRawType);
            Add(image, L.Pick(lang, "色彩空间", "Color space"), FirstSubEnum(subIfds, TagColorSpace, ColorSpaceNames, lang) ?? meta.ColorSpace);
            string iccDisplay = meta.IccProfile;
            if (string.IsNullOrEmpty(iccDisplay) && meta.ExifColorSpaceAdobeRgb)
                iccDisplay = L.Pick(lang, "Adobe RGB（EXIF 标记）", "Adobe RGB (EXIF tag)");
            Add(image, L.Pick(lang, "ICC 配置文件", "ICC profile"), iccDisplay);
            if (meta.Orientation != 1)
                Add(image, L.Pick(lang, "方向", "Orientation"), "EXIF Orientation " + meta.Orientation);
            Add(image, L.Pick(lang, "软件 / 固件", "Software / firmware"), meta.Software);
            Add(image, L.Pick(lang, "文件格式", "File format"), meta.FormatLabel);
            Add(image, L.Pick(lang, "文件大小", "File size"), meta.FileSizeDisplay);
            Add(image, L.Pick(lang, "EXIF 版本", "EXIF version"), FirstSub(subIfds, TagExifVersion));
            AddSection(sections, image);

            var time = new InfoSection(L.Pick(lang, "时间", "Time"));
            Add(time, L.Pick(lang, "拍摄时间", "Date taken"), dateOriginal);
            if (dateDigitized != null && dateDigitized != dateOriginal)
                Add(time, L.Pick(lang, "数字化时间", "Date digitized"), dateDigitized);
            if (dateModified != null && dateModified != dateOriginal)
                Add(time, L.Pick(lang, "文件修改时间", "Date modified"), dateModified);
            Add(time, L.Pick(lang, "时区", "Time zone"), tz);
            AddSection(sections, time);

            if (meta.HasGps)
            {
                var location = new InfoSection(L.Pick(lang, "位置", "Location"));
                Add(location, L.Pick(lang, "国家", "Country"), meta.Country);
                Add(location, L.Pick(lang, "省/州", "Region"), meta.Region);
                Add(location, L.Pick(lang, "城市", "City"), meta.City);
                Add(location, L.Pick(lang, "区 / 街道", "Suburb"), meta.Suburb);
                if (meta.Latitude.HasValue && meta.Longitude.HasValue)
                {
                    Add(location, L.Pick(lang, "纬度", "Latitude"), FormatCoordinate(meta.Latitude.Value, true));
                    Add(location, L.Pick(lang, "经度", "Longitude"), FormatCoordinate(meta.Longitude.Value, false));
                }
                if (meta.Altitude.HasValue)
                    Add(location, L.Pick(lang, "海拔", "Altitude"), Num(meta.Altitude.Value) + " m");
                AddSection(sections, location);
            }

            var credits = new InfoSection(L.Pick(lang, "作者与版权", "Author & copyright"));
            Add(credits, L.Pick(lang, "作者", "Artist"), Str(ifd0, TagArtist));
            Add(credits, L.Pick(lang, "版权", "Copyright"), CleanText(Str(ifd0, TagCopyright)));
            Add(credits, L.Pick(lang, "图像描述", "Image description"), CleanText(Str(ifd0, TagImageDescription)));
            Add(credits, L.Pick(lang, "用户注释", "User comment"), CleanUserComment(FirstSub(subIfds, 0x9286)));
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

        private const string XmpNamespace = "http://ns.adobe.com/xap/1.0/";

        /// <summary>
        /// Star rating (xmp:Rating, 0-5). A Lightroom-style sidecar file next to the photo wins
        /// (e.g. IMG_0841.xmp for IMG_0841.CR3, or IMG_0841.CR3.xmp); otherwise the XMP embedded in
        /// the file itself is used (JPEG APP1 XMP, DNG/CR3/ARW XMP packets).
        /// </summary>
        private static int? ReadRating(IReadOnlyList<MDirectory> dirs, string filePath)
        {
            int? sidecar = ReadSidecarRating(filePath);
            if (sidecar.HasValue)
                return sidecar;

            foreach (var dir in dirs)
            {
                var xmp = dir as XmpDirectory;
                if (xmp == null || xmp.IsEmpty || xmp.XmpMeta == null)
                    continue;
                int? rating = GetXmpRating(xmp.XmpMeta);
                if (rating.HasValue)
                    return rating;
            }
            return null;
        }

        private static int? GetXmpRating(IXmpMeta meta)
        {
            try
            {
                if (meta != null && meta.DoesPropertyExist(XmpNamespace, "Rating"))
                {
                    int rating = meta.GetPropertyInteger(XmpNamespace, "Rating");
                    if (rating >= 0 && rating <= 5)
                        return rating;
                }
            }
            catch
            {
                // Malformed rating value: ignore.
            }
            return null;
        }

        private static int? ReadSidecarRating(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath))
                    return null;
                string withoutExtension = Path.Combine(
                    Path.GetDirectoryName(filePath) ?? string.Empty,
                    Path.GetFileNameWithoutExtension(filePath));
                string fullPath = filePath;
                var candidates = new[]
                {
                    withoutExtension + ".xmp",
                    withoutExtension + ".XMP",
                    fullPath + ".xmp",
                    fullPath + ".XMP",
                };
                foreach (var candidate in candidates)
                {
                    if (!File.Exists(candidate))
                        continue;
                    using (var stream = File.Open(candidate, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete))
                    {
                        var meta = XmpMetaFactory.Parse(stream, new ParseOptions());
                        int? rating = GetXmpRating(meta);
                        if (rating.HasValue)
                            return rating;
                    }
                }
            }
            catch
            {
                // A broken sidecar file is ignored.
            }
            return null;
        }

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

        private static string FirstSub(List<MDirectory> dirs, int tag)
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

        private static int? FirstSubInt(List<MDirectory> dirs, int tag)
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

        private static double? FirstSubDouble(List<MDirectory> dirs, int tag)
        {
            foreach (var dir in dirs)
            {
                var value = Dbl(dir, tag);
                if (value.HasValue)
                    return value;
            }
            return null;
        }

        private static string FirstSubEnum(List<MDirectory> dirs, int tag, Dictionary<int, string[]> names, UiLanguage lang)
        {
            foreach (var dir in dirs)
            {
                var value = Int(dir, tag);
                if (value.HasValue)
                {
                    string[] localized;
                    if (names.TryGetValue(value.Value, out localized))
                        return L.Pick(lang, localized[0], localized[1]);
                    var description = Str(dir, tag);
                    if (description != null)
                        return description;
                }
            }
            return null;
        }

        /// <summary>
        /// LensSpecification (0xA432) is four RATIONALs: min/max focal length (mm) and min/max
        /// aperture (f-number). MetadataExtractor's default description prints raw fractions such as
        /// "1551800/699009-1081/64mm f/1.8-2.8"; format them as "2.22-16.89mm f/1.78-2.8" instead
        /// (focal ranges collapsed when equal, aperture omitted when the camera writes 0).
        /// </summary>
        private static string FirstLensSpecification(List<MDirectory> dirs)
        {
            foreach (var dir in dirs)
            {
                if (dir == null || !dir.ContainsTag(TagLensSpecification))
                    continue;
                var formatted = TryFormatLensSpecification(dir);
                if (formatted != null)
                    return formatted;
                var raw = Str(dir, TagLensSpecification);
                if (raw != null)
                    return raw;
            }
            return null;
        }

        private static string TryFormatLensSpecification(MDirectory dir)
        {
            try
            {
                var spec = dir.GetRationalArray(TagLensSpecification);
                if (spec == null || spec.Length < 4)
                    return null;

                double minFocal = spec[0].ToDouble();
                double maxFocal = spec[1].ToDouble();
                double minAperture = spec[2].ToDouble();
                double maxAperture = spec[3].ToDouble();
                if (double.IsNaN(minFocal) || double.IsNaN(maxFocal) || minFocal <= 0 || maxFocal <= 0)
                    return null;
                if (maxFocal < minFocal)
                    maxFocal = minFocal;

                string focalMin = Num(minFocal);
                string focalMax = Num(maxFocal);
                string result = focalMin == focalMax ? focalMin + "mm" : focalMin + "-" + focalMax + "mm";

                if (!double.IsNaN(minAperture) && !double.IsNaN(maxAperture) && minAperture > 0 && maxAperture > 0)
                {
                    if (maxAperture < minAperture)
                        maxAperture = minAperture;
                    string apertureMin = Num(minAperture);
                    string apertureMax = Num(maxAperture);
                    result += " f/" + (apertureMin == apertureMax ? apertureMin : apertureMin + "-" + apertureMax);
                }
                return result;
            }
            catch
            {
                return null;
            }
        }

        // Each entry is { Chinese, English }.

        private static readonly Dictionary<int, string[]> ExposureProgramNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "未定义", "Not defined" } },
            { 1, new[] { "手动 (M)", "Manual (M)" } },
            { 2, new[] { "程序自动 (P)", "Normal program (P)" } },
            { 3, new[] { "光圈优先 (A)", "Aperture priority (A)" } },
            { 4, new[] { "快门优先 (S)", "Shutter priority (S)" } },
            { 5, new[] { "创意程序", "Creative program" } },
            { 6, new[] { "运动模式", "Action program" } },
            { 7, new[] { "人像模式", "Portrait mode" } },
            { 8, new[] { "风景模式", "Landscape mode" } },
            { 9, new[] { "B 门", "Bulb" } },
        };

        private static readonly Dictionary<int, string[]> ExposureModeNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "自动曝光", "Auto exposure" } },
            { 1, new[] { "手动曝光", "Manual exposure" } },
            { 2, new[] { "自动包围曝光", "Auto bracket" } },
        };

        private static readonly Dictionary<int, string[]> MeteringModeNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "未知", "Unknown" } },
            { 1, new[] { "平均测光", "Average" } },
            { 2, new[] { "中央重点平均测光", "Center-weighted average" } },
            { 3, new[] { "点测光", "Spot" } },
            { 4, new[] { "多点测光", "Multi spot" } },
            { 5, new[] { "多重测光（评价测光）", "Multi-segment / evaluative" } },
            { 6, new[] { "局部测光", "Partial" } },
            { 255, new[] { "其他", "Other" } },
        };

        private static readonly Dictionary<int, string[]> FlashNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "未闪光", "Flash did not fire" } },
            { 1, new[] { "已闪光", "Flash fired" } },
            { 5, new[] { "已闪光，未检测到回光", "Fired, return light not detected" } },
            { 7, new[] { "已闪光，检测到回光", "Fired, return light detected" } },
            { 8, new[] { "强制闪光（未闪光）", "On, did not fire" } },
            { 9, new[] { "强制闪光", "On, fired" } },
            { 13, new[] { "强制闪光，未检测到回光", "On, fired, return light not detected" } },
            { 15, new[] { "强制闪光，检测到回光", "On, fired, return light detected" } },
            { 16, new[] { "关闭（未闪光）", "Off, did not fire" } },
            { 20, new[] { "关闭（未闪光）", "Off, did not fire" } },
            { 24, new[] { "自动（未闪光）", "Auto, did not fire" } },
            { 25, new[] { "自动闪光", "Auto, fired" } },
            { 29, new[] { "自动闪光，未检测到回光", "Auto, fired, return light not detected" } },
            { 31, new[] { "自动闪光，检测到回光", "Auto, fired, return light detected" } },
            { 32, new[] { "无闪光功能", "No flash function" } },
        };

        private static readonly Dictionary<int, string[]> WhiteBalanceNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "自动白平衡", "Auto white balance" } },
            { 1, new[] { "手动白平衡", "Manual white balance" } },
        };

        private static readonly Dictionary<int, string[]> LightSourceNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "未知", "Unknown" } },
            { 1, new[] { "日光", "Daylight" } },
            { 2, new[] { "荧光灯", "Fluorescent" } },
            { 3, new[] { "钨丝灯", "Tungsten (incandescent)" } },
            { 4, new[] { "闪光灯", "Flash" } },
            { 9, new[] { "晴天", "Fine weather" } },
            { 10, new[] { "阴天", "Cloudy" } },
            { 11, new[] { "阴影", "Shade" } },
            { 12, new[] { "日光色荧光灯", "Daylight fluorescent" } },
            { 13, new[] { "日白荧光灯", "Day white fluorescent" } },
            { 14, new[] { "冷白荧光灯", "Cool white fluorescent" } },
            { 15, new[] { "白荧光灯", "White fluorescent" } },
            { 17, new[] { "标准光 A", "Standard light A" } },
            { 18, new[] { "标准光 B", "Standard light B" } },
            { 19, new[] { "标准光 C", "Standard light C" } },
            { 20, new[] { "D55", "D55" } },
            { 21, new[] { "D65", "D65" } },
            { 22, new[] { "D75", "D75" } },
            { 23, new[] { "D50", "D50" } },
            { 24, new[] { "ISO 影棚钨丝灯", "ISO studio tungsten" } },
            { 255, new[] { "其他", "Other" } },
        };

        private static readonly Dictionary<int, string[]> SceneCaptureTypeNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "标准", "Standard" } },
            { 1, new[] { "风景", "Landscape" } },
            { 2, new[] { "人像", "Portrait" } },
            { 3, new[] { "夜景", "Night scene" } },
        };

        private static readonly Dictionary<int, string[]> CustomRenderedNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "正常处理", "Normal process" } },
            { 1, new[] { "自定义处理", "Custom process" } },
        };

        private static readonly Dictionary<int, string[]> ToneNames = new Dictionary<int, string[]>
        {
            { 0, new[] { "标准", "Normal" } },
            { 1, new[] { "低 / 柔和", "Low / soft" } },
            { 2, new[] { "高 / 强烈", "High / hard" } },
        };

        private static readonly Dictionary<int, string[]> ColorSpaceNames = new Dictionary<int, string[]>
        {
            { 1, new[] { "sRGB", "sRGB" } },
            { 2, new[] { "Adobe RGB", "Adobe RGB" } },
            { 65535, new[] { "未校准", "Uncalibrated" } },
        };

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

        /// <summary>
        /// Estimates the 35 mm equivalent focal length when EXIF FocalLengthIn35mmFormat (0xA405) is
        /// absent (e.g. Canon EOS 7D, APS-C): sensor width from FocalPlaneXResolution +
        /// FocalPlaneResolutionUnit + ExifImageWidth, sensor height from the pixel aspect, then
        /// equivalent = focal × 43.27 mm / sensor diagonal, rounded to whole millimetres.
        /// </summary>
        private static double? EstimateFocalLength35(List<MDirectory> exifSubIfds, double focalMm)
        {
            var resolution = FirstSubDouble(exifSubIfds, TagFocalPlaneXResolution);
            var unit = FirstSubInt(exifSubIfds, TagFocalPlaneResolutionUnit);
            var pixelWidth = FirstSubInt(exifSubIfds, TagExifImageWidth);
            var pixelHeight = FirstSubInt(exifSubIfds, TagExifImageHeight);
            if (!resolution.HasValue || resolution.Value <= 0 || !unit.HasValue ||
                !pixelWidth.HasValue || !pixelHeight.HasValue || pixelWidth.Value <= 0 || pixelHeight.Value <= 0)
                return null;

            double unitMm;
            switch (unit.Value)
            {
                case 2: unitMm = 25.4; break;   // inch
                case 3: unitMm = 10.0; break;   // centimetre
                case 4: unitMm = 1.0; break;    // millimetre
                case 5: unitMm = 0.001; break;  // micrometre
                default: return null;
            }

            double sensorWidthMm = pixelWidth.Value / (resolution.Value / unitMm);
            double sensorHeightMm = sensorWidthMm * pixelHeight.Value / pixelWidth.Value;
            double diagonalMm = Math.Sqrt(sensorWidthMm * sensorWidthMm + sensorHeightMm * sensorHeightMm);
            if (diagonalMm < 1.0 || diagonalMm > 200.0)
                return null;

            const double FullFrameDiagonalMm = 43.2666153;
            double equivalent = focalMm * FullFrameDiagonalMm / diagonalMm;
            if (equivalent <= 0 || equivalent > 5000)
                return null;
            return Math.Round(equivalent, MidpointRounding.AwayFromZero);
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
    }
}
