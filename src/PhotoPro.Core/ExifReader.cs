using QuickLookPro.Geo;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Exif.Makernotes;
using MetadataExtractor.Formats.Iptc;
using MetadataExtractor.Formats.Jpeg;
using MetadataExtractor.Formats.Png;
using MetadataExtractor.Formats.Xmp;
using XmpCore;
using XmpCore.Options;
using MDirectory = MetadataExtractor.Directory;

namespace PhotoPro.Core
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
        private const int TagSonyLensId = 0xB027; // SonyType1Makernote Lens ID / LensType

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

        public static PhotoMetadata Read(string path, UiLanguage language = null)
        {
            language = language ?? UiLanguage.Chinese;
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
            // Numeric Sony Lens ID (MakerNote 0xB027) mapped through the Minolta/Sony lens table;
            // used when the file has no LensModel (0xA434). 65535 means E-mount / no numeric ID.
            var sonyMakernote = dirs.OfType<SonyType1MakernoteDirectory>().FirstOrDefault();
            int? sonyLensId = sonyMakernote != null ? Int(sonyMakernote, TagSonyLensId) : null;
            string sonyLensName = null;
            if (sonyLensId.HasValue && sonyLensId.Value > 0 && sonyLensId.Value != 65535)
                SonyLensIds.TryGetName(sonyLensId.Value, out sonyLensName);
            var lensMake = FirstSub(subIfds, TagLensMake);
            if (string.IsNullOrEmpty(lensMake))
                lensMake = FirstSonyString(dirs, "Lens ID", true);
            if (IsMeaninglessLensId(lensMake))
                lensMake = null;
            meta.LensMake = lensMake;
            meta.LensDisplay = lensModel;
            if (string.IsNullOrEmpty(meta.LensDisplay) && !string.IsNullOrEmpty(sonyLensName))
                meta.LensDisplay = sonyLensName;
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
            // HDR gain map metadata (iPhones): XMP HDRGainMap headroom reported by MetadataExtractor.
            try
            {
                foreach (var d in dirs)
                {
                    if (d == null) continue;
                    foreach (var tag in d.Tags)
                    {
                        if (string.Equals(tag.Name, "HDR Gain Map Headroom", StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrWhiteSpace(tag.Description))
                        {
                            meta.HdrInfo = "HDR gain map · " + tag.Description.Trim() + "× headroom";
                            break;
                        }
                    }
                    if (!string.IsNullOrEmpty(meta.HdrInfo)) break;
                }
            }
            catch
            {
                // HDR metadata is best-effort.
            }
            // Apple HDR gain map metadata (XMP HDRGainMapHeadroom): scan the container bytes
            // directly (MetadataExtractor's XMP directory does not expose the custom namespace).
            if (string.IsNullOrEmpty(meta.HdrInfo) && (kind == PhotoKind.Heif || kind == PhotoKind.Avif))
            {
                try
                {
                    using (var fs = new FileStream(meta.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        int toRead = (int)Math.Min(fs.Length, 4L * 1024 * 1024);
                        var buffer = new byte[toRead];
                        int read = 0;
                        while (read < toRead)
                        {
                            int n = fs.Read(buffer, read, toRead - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        double headroom;
                        int gainVersion;
                        if (HdrHeic.TryParseAppleGainMap(buffer, out headroom, out gainVersion))
                            meta.HdrInfo = string.Format(CultureInfo.InvariantCulture, "HDR gain map · {0:0.###}× headroom", headroom);
                    }
                }
                catch
                {
                    // HDR metadata is best-effort.
                }
            }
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
                    // MetadataExtractor 2.10 returns a nullable GeoLocation struct.
                    var location = gps.GetGeoLocation();
                    if (location.HasValue && !location.Value.IsZero)
                    {
                        meta.HasGps = true;
                        meta.Latitude = location.Value.Latitude;
                        meta.Longitude = location.Value.Longitude;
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
                    var place = geocoder != null ? geocoder.Lookup(meta.Latitude.Value, meta.Longitude.Value, lang != null && lang.IsTraditionalChinese ? GeoLanguage.ChineseTraditional : lang != null && lang.IsSimplifiedChinese ? GeoLanguage.Chinese : GeoLanguage.English) : null;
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

            var shooting = new InfoSection(lang.Get(LocKeys.T0010));
            Add(shooting, lang.Get(LocKeys.T0011), meta.Shutter);
            Add(shooting, lang.Get(LocKeys.T0012), meta.Aperture);
            Add(shooting, "ISO", meta.Iso);
            Add(shooting, lang.Get(LocKeys.T0013), meta.ExposureComp);
            Add(shooting, lang.Get(LocKeys.T0014), FirstSubEnum(subIfds, TagExposureProgram, ExposureProgramNames, lang));
            Add(shooting, lang.Get(LocKeys.T0015), FirstSubEnum(subIfds, TagExposureMode, ExposureModeNames, lang));
            Add(shooting, lang.Get(LocKeys.T0016), FirstSubEnum(subIfds, TagMeteringMode, MeteringModeNames, lang));
            Add(shooting, lang.Get(LocKeys.T0017), FirstSubEnum(subIfds, TagFlash, FlashNames, lang));
            Add(shooting, lang.Get(LocKeys.T0018), FirstSubEnum(subIfds, TagWhiteBalanceMode, WhiteBalanceNames, lang) ?? FirstSubEnum(subIfds, TagLightSource, LightSourceNames, lang));
            Add(shooting, lang.Get(LocKeys.T0019), meta.Focal);
            Add(shooting, lang.Get(LocKeys.T0020), meta.Focal35);
            var maxAperture = FirstSubDouble(subIfds, TagMaxApertureValue);
            if (maxAperture.HasValue && maxAperture.Value > 0)
                Add(shooting, lang.Get(LocKeys.T0021), "f/" + Num(maxAperture.Value));
            var brightness = FirstSubDouble(subIfds, TagBrightnessValue);
            if (brightness.HasValue)
                Add(shooting, lang.Get(LocKeys.T0022), Num(brightness.Value));
            var shutterApex = FirstSubDouble(subIfds, TagShutterSpeedValue);
            if (shutterApex.HasValue)
                Add(shooting, lang.Get(LocKeys.T0023), Num(shutterApex.Value));
            var apertureApex = FirstSubDouble(subIfds, TagApertureValue);
            if (apertureApex.HasValue)
                Add(shooting, lang.Get(LocKeys.T0024), Num(apertureApex.Value));
            var zoom = FirstSubDouble(subIfds, TagDigitalZoomRatio);
            if (zoom.HasValue && zoom.Value > 0 && Math.Abs(zoom.Value - 1.0) > 0.001)
                Add(shooting, lang.Get(LocKeys.T0025), Num(zoom.Value) + "×");
            Add(shooting, lang.Get(LocKeys.T0026), FirstSubEnum(subIfds, TagSceneCaptureType, SceneCaptureTypeNames, lang));
            Add(shooting, lang.Get(LocKeys.T0027), FirstSubEnum(subIfds, TagCustomRendered, CustomRenderedNames, lang));
            Add(shooting, lang.Get(LocKeys.T0028), FirstSubEnum(subIfds, TagContrast, ToneNames, lang));
            Add(shooting, lang.Get(LocKeys.T0029), FirstSubEnum(subIfds, TagSaturation, ToneNames, lang));
            Add(shooting, lang.Get(LocKeys.T0030), FirstSubEnum(subIfds, TagSharpness, ToneNames, lang));
            AddSection(sections, shooting);

            var gear = new InfoSection(lang.Get(LocKeys.T0031));
            Add(gear, lang.Get(LocKeys.T0032), meta.CameraDisplay);
            Add(gear, lang.Get(LocKeys.T0033), makeRaw);
            Add(gear, lang.Get(LocKeys.T0034), meta.LensDisplay);
            Add(gear, lang.Get(LocKeys.T0035), meta.LensMake);
            Add(gear, lang.Get(LocKeys.T0036), FirstLensSpecification(subIfds));
            Add(gear, lang.Get(LocKeys.T0037), FirstSub(subIfds, TagLensSerialNumber));
            Add(gear, lang.Get(LocKeys.T0038), FirstSub(subIfds, TagBodySerialNumber));
            Add(gear, lang.Get(LocKeys.T0039), FirstSub(subIfds, TagCameraOwnerName));
            if (sonyLensId.HasValue && sonyLensId.Value > 0 && sonyLensId.Value != 65535)
            {
                string idText = sonyLensId.Value.ToString(CultureInfo.InvariantCulture);
                Add(gear, lang.Get(LocKeys.T0273), !string.IsNullOrEmpty(sonyLensName) ? idText + " → " + sonyLensName : idText);
            }
            AddSection(sections, gear);

            var image = new InfoSection(lang.Get(LocKeys.T0040));
            Add(image, lang.Get(LocKeys.T0041), meta.DimensionsDisplay);
            if (meta.BitsPerSample.HasValue)
                Add(image, lang.Get(LocKeys.T0042), meta.BitsPerSample.Value + " bit");
            Add(image, lang.Get(LocKeys.T0043), sonyRawType);
            Add(image, lang.Get(LocKeys.T0044), FirstSubEnum(subIfds, TagColorSpace, ColorSpaceNames, lang) ?? meta.ColorSpace);
            string iccDisplay = meta.IccProfile;
            if (string.IsNullOrEmpty(iccDisplay) && meta.ExifColorSpaceAdobeRgb)
                iccDisplay = lang.Get(LocKeys.T0045);
            Add(image, lang.Get(LocKeys.T0046), iccDisplay);
            Add(image, lang.Get(LocKeys.T0274), meta.HdrInfo);
            if (meta.Orientation != 1)
                Add(image, lang.Get(LocKeys.T0047), "EXIF Orientation " + meta.Orientation);
            Add(image, lang.Get(LocKeys.T0048), meta.Software);
            Add(image, lang.Get(LocKeys.T0049), meta.FormatLabel);
            Add(image, lang.Get(LocKeys.T0050), meta.FileSizeDisplay);
            Add(image, lang.Get(LocKeys.T0051), FirstSub(subIfds, TagExifVersion));
            AddSection(sections, image);

            var time = new InfoSection(lang.Get(LocKeys.T0052));
            Add(time, lang.Get(LocKeys.T0053), dateOriginal);
            if (dateDigitized != null && dateDigitized != dateOriginal)
                Add(time, lang.Get(LocKeys.T0054), dateDigitized);
            if (dateModified != null && dateModified != dateOriginal)
                Add(time, lang.Get(LocKeys.T0055), dateModified);
            Add(time, lang.Get(LocKeys.T0056), tz);
            AddSection(sections, time);

            bool hasGpsExtras = gps != null &&
                (RationalValue(gps, GpsDirectory.TagImgDirection).HasValue ||
                 DmsValue(gps, GpsDirectory.TagDestLatitude).HasValue ||
                 DmsValue(gps, GpsDirectory.TagDestLongitude).HasValue ||
                 RationalValue(gps, GpsDirectory.TagDestBearing).HasValue ||
                 RationalValue(gps, GpsDirectory.TagTrack).HasValue ||
                 RationalValue(gps, GpsDirectory.TagSpeed).HasValue ||
                 RationalValue(gps, GpsDirectory.TagDestDistance).HasValue);
            if (meta.HasGps || hasGpsExtras)
            {
                var location = new InfoSection(lang.Get(LocKeys.T0057));
                Add(location, lang.Get(LocKeys.T0058), meta.Country);
                Add(location, lang.Get(LocKeys.T0059), meta.Region);
                Add(location, lang.Get(LocKeys.T0060), meta.City);
                Add(location, lang.Get(LocKeys.T0061), meta.Suburb);
                if (meta.Latitude.HasValue && meta.Longitude.HasValue)
                {
                    Add(location, lang.Get(LocKeys.T0062), FormatCoordinate(meta.Latitude.Value, true));
                    Add(location, lang.Get(LocKeys.T0063), FormatCoordinate(meta.Longitude.Value, false));
                }
                if (meta.Altitude.HasValue)
                    Add(location, lang.Get(LocKeys.T0064), Num(meta.Altitude.Value) + " m");
                if (gps != null)
                {
                    double? imgDirection = RationalValue(gps, GpsDirectory.TagImgDirection);
                    if (imgDirection.HasValue)
                        Add(location, lang.Get(LocKeys.T0264), FormatAngle(imgDirection.Value) + " · " + DirectionRefText(gps, GpsDirectory.TagImgDirectionRef, lang));
                    double? destLatitude = DmsValue(gps, GpsDirectory.TagDestLatitude);
                    if (destLatitude.HasValue)
                    {
                        double signed = string.Equals(gps.GetString(GpsDirectory.TagDestLatitudeRef), "S", StringComparison.OrdinalIgnoreCase) ? -destLatitude.Value : destLatitude.Value;
                        Add(location, lang.Get(LocKeys.T0265), FormatCoordinate(signed, true));
                    }
                    double? destLongitude = DmsValue(gps, GpsDirectory.TagDestLongitude);
                    if (destLongitude.HasValue)
                    {
                        double signed = string.Equals(gps.GetString(GpsDirectory.TagDestLongitudeRef), "W", StringComparison.OrdinalIgnoreCase) ? -destLongitude.Value : destLongitude.Value;
                        Add(location, lang.Get(LocKeys.T0266), FormatCoordinate(signed, false));
                    }
                    double? destBearing = RationalValue(gps, GpsDirectory.TagDestBearing);
                    if (destBearing.HasValue)
                        Add(location, lang.Get(LocKeys.T0267), FormatAngle(destBearing.Value) + " · " + DirectionRefText(gps, GpsDirectory.TagDestBearingRef, lang));
                    double? track = RationalValue(gps, GpsDirectory.TagTrack);
                    if (track.HasValue)
                        Add(location, lang.Get(LocKeys.T0269), FormatAngle(track.Value) + " · " + DirectionRefText(gps, GpsDirectory.TagTrackRef, lang));
                    double? speed = RationalValue(gps, GpsDirectory.TagSpeed);
                    if (speed.HasValue)
                        Add(location, lang.Get(LocKeys.T0270), Num(speed.Value) + " " + SpeedOrDistanceUnit(gps.GetString(GpsDirectory.TagSpeedRef)));
                    double? destDistance = RationalValue(gps, GpsDirectory.TagDestDistance);
                    if (destDistance.HasValue)
                        Add(location, lang.Get(LocKeys.T0268), Num(destDistance.Value) + " " + SpeedOrDistanceUnit(gps.GetString(GpsDirectory.TagDestDistanceRef)));
                }
                AddSection(sections, location);
            }

            var credits = new InfoSection(lang.Get(LocKeys.T0065));
            Add(credits, lang.Get(LocKeys.T0066), Str(ifd0, TagArtist));
            Add(credits, lang.Get(LocKeys.T0067), CleanText(Str(ifd0, TagCopyright)));
            Add(credits, lang.Get(LocKeys.T0068), CleanText(Str(ifd0, TagImageDescription)));
            Add(credits, lang.Get(LocKeys.T0069), CleanUserComment(FirstSub(subIfds, 0x9286)));
            AddSection(sections, credits);

            var iptc = dirs.OfType<IptcDirectory>().FirstOrDefault();
            if (iptc != null)
            {
                var iptcSection = new InfoSection(lang.Get(LocKeys.T0252));
                Add(iptcSection, lang.Get(LocKeys.T0253), CleanText(Str(iptc, IptcDirectory.TagObjectName)));
                Add(iptcSection, lang.Get(LocKeys.T0254), CleanText(Str(iptc, IptcDirectory.TagHeadline)));
                Add(iptcSection, lang.Get(LocKeys.T0255), CleanText(Str(iptc, IptcDirectory.TagCaption)));
                string keywords = CleanText(Str(iptc, IptcDirectory.TagKeywords));
                if (!string.IsNullOrEmpty(keywords))
                    keywords = keywords.Replace(";", ", ");
                Add(iptcSection, lang.Get(LocKeys.T0256), keywords);
                Add(iptcSection, lang.Get(LocKeys.T0257), CleanText(Str(iptc, IptcDirectory.TagByLine)));
                Add(iptcSection, lang.Get(LocKeys.T0258), CleanText(Str(iptc, IptcDirectory.TagByLineTitle)));
                Add(iptcSection, lang.Get(LocKeys.T0259), CleanText(Str(iptc, IptcDirectory.TagCredit)));
                Add(iptcSection, lang.Get(LocKeys.T0260), CleanText(Str(iptc, IptcDirectory.TagSource)));
                Add(iptcSection, lang.Get(LocKeys.T0261), CleanText(Str(iptc, IptcDirectory.TagCopyrightNotice)));
                string dateCreated = CleanText(Str(iptc, IptcDirectory.TagDateCreated));
                if (!string.IsNullOrEmpty(dateCreated))
                    dateCreated = dateCreated.Replace(':', '-');
                Add(iptcSection, lang.Get(LocKeys.T0262), dateCreated);
                Add(iptcSection, lang.Get(LocKeys.T0058), CleanText(Str(iptc, IptcDirectory.TagCountryOrPrimaryLocationName)));
                Add(iptcSection, lang.Get(LocKeys.T0263), CleanText(Str(iptc, IptcDirectory.TagProvinceOrState)));
                Add(iptcSection, lang.Get(LocKeys.T0060), CleanText(Str(iptc, IptcDirectory.TagCity)));
                AddSection(sections, iptcSection);
            }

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

        public static int? ReadSidecarRating(string filePath)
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

        private static string FirstSubEnum(List<MDirectory> dirs, int tag, Dictionary<int, string> names, UiLanguage lang)
        {
            foreach (var dir in dirs)
            {
                var value = Int(dir, tag);
                if (value.HasValue)
                {
                    string key;
                    if (names.TryGetValue(value.Value, out key))
                        return lang.Get(key);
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

        private static readonly Dictionary<int, string> ExposureProgramNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0170 },
            { 1, LocKeys.T0171 },
            { 2, LocKeys.T0172 },
            { 3, LocKeys.T0173 },
            { 4, LocKeys.T0174 },
            { 5, LocKeys.T0175 },
            { 6, LocKeys.T0176 },
            { 7, LocKeys.T0177 },
            { 8, LocKeys.T0178 },
            { 9, LocKeys.T0179 },
        };

        private static readonly Dictionary<int, string> ExposureModeNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0180 },
            { 1, LocKeys.T0181 },
            { 2, LocKeys.T0182 },
        };

        private static readonly Dictionary<int, string> MeteringModeNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0183 },
            { 1, LocKeys.T0184 },
            { 2, LocKeys.T0185 },
            { 3, LocKeys.T0186 },
            { 4, LocKeys.T0187 },
            { 5, LocKeys.T0188 },
            { 6, LocKeys.T0189 },
            { 255, LocKeys.T0190 },
        };

        private static readonly Dictionary<int, string> FlashNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0191 },
            { 1, LocKeys.T0192 },
            { 5, LocKeys.T0193 },
            { 7, LocKeys.T0194 },
            { 8, LocKeys.T0195 },
            { 9, LocKeys.T0196 },
            { 13, LocKeys.T0197 },
            { 15, LocKeys.T0198 },
            { 16, LocKeys.T0199 },
            { 20, LocKeys.T0199 },
            { 24, LocKeys.T0200 },
            { 25, LocKeys.T0201 },
            { 29, LocKeys.T0202 },
            { 31, LocKeys.T0203 },
            { 32, LocKeys.T0204 },
        };

        private static readonly Dictionary<int, string> WhiteBalanceNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0205 },
            { 1, LocKeys.T0206 },
        };

        private static readonly Dictionary<int, string> LightSourceNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0183 },
            { 1, LocKeys.T0207 },
            { 2, LocKeys.T0208 },
            { 3, LocKeys.T0209 },
            { 4, LocKeys.T0017 },
            { 9, LocKeys.T0210 },
            { 10, LocKeys.T0211 },
            { 11, LocKeys.T0212 },
            { 12, LocKeys.T0213 },
            { 13, LocKeys.T0214 },
            { 14, LocKeys.T0215 },
            { 15, LocKeys.T0216 },
            { 17, LocKeys.T0217 },
            { 18, LocKeys.T0218 },
            { 19, LocKeys.T0219 },
            { 20, LocKeys.T0220 },
            { 21, LocKeys.T0221 },
            { 22, LocKeys.T0222 },
            { 23, LocKeys.T0223 },
            { 24, LocKeys.T0224 },
            { 255, LocKeys.T0190 },
        };

        private static readonly Dictionary<int, string> SceneCaptureTypeNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0225 },
            { 1, LocKeys.T0226 },
            { 2, LocKeys.T0227 },
            { 3, LocKeys.T0228 },
        };

        private static readonly Dictionary<int, string> CustomRenderedNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0229 },
            { 1, LocKeys.T0230 },
        };

        private static readonly Dictionary<int, string> ToneNames = new Dictionary<int, string>
        {
            { 0, LocKeys.T0231 },
            { 1, LocKeys.T0232 },
            { 2, LocKeys.T0233 },
        };

        private static readonly Dictionary<int, string> ColorSpaceNames = new Dictionary<int, string>
        {
            { 1, LocKeys.T0234 },
            { 2, LocKeys.T0235 },
            { 65535, LocKeys.T0236 },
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

        private static double? RationalValue(GpsDirectory gps, int tag)
        {
            try
            {
                object value = gps.GetObject(tag);
                if (value is Rational)
                    return ((Rational)value).ToDouble();
                var array = value as Rational[];
                if (array != null && array.Length > 0)
                    return array[0].ToDouble();
            }
            catch
            {
                // Malformed GPS value: ignore.
            }
            return null;
        }

        private static double? DmsValue(GpsDirectory gps, int tag)
        {
            try
            {
                var array = gps.GetObject(tag) as Rational[];
                if (array != null && array.Length >= 3)
                    return array[0].ToDouble() + array[1].ToDouble() / 60.0 + array[2].ToDouble() / 3600.0;
                object value = gps.GetObject(tag);
                if (value is Rational)
                    return ((Rational)value).ToDouble();
            }
            catch
            {
                // Malformed GPS value: ignore.
            }
            return null;
        }

        private static string FormatAngle(double degrees)
        {
            return Num(degrees) + "°";
        }

        private static string DirectionRefText(GpsDirectory gps, int tag, UiLanguage lang)
        {
            string reference = null;
            try { reference = gps.GetString(tag); } catch { }
            bool magnetic = string.Equals(reference != null ? reference.Trim() : null, "M", StringComparison.OrdinalIgnoreCase);
            return magnetic ? lang.Get(LocKeys.T0272) : lang.Get(LocKeys.T0271);
        }

        private static string SpeedOrDistanceUnit(string reference)
        {
            string r = reference != null ? reference.Trim().ToUpperInvariant() : string.Empty;
            if (r == "M") return "mph";
            if (r == "N") return "kn";
            return "km/h";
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
