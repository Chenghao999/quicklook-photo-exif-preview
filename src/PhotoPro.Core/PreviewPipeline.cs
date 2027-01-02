using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace PhotoPro.Core
{
    public enum PreviewSourceKind
    {
        None = 0,
        /// <summary>The UI decodes the original file through WIC (JPEG, PNG, TIFF, ...).</summary>
        OriginalFile,
        /// <summary>Full or preview-size JPEG embedded in the RAW file (JpgFromRaw / PreviewImage).</summary>
        EmbeddedJpeg,
        /// <summary>Camera thumbnail extracted by LibRaw.</summary>
        LibRawThumbnail,
        /// <summary>Sensor data developed by LibRaw (half size, camera white balance).</summary>
        LibRawSensor,
        /// <summary>Decoded by the bundled libheif.</summary>
        HeifDecoded,
        /// <summary>Uncompressed 16-bit linear RGB DNG decoded by the built-in LinearDngReader.</summary>
        LinearDng,
        /// <summary>HEVC preview embedded in a Canon CR3 (HDR PQ or SDR), decoded with libde265.</summary>
        Cr3Hevc,
        /// <summary>Sensor data decoded by the LibRaw 202611 snapshot bridge (Sony ARW6 / Nikon HE NEF).</summary>
        Raw23Sensor,
        /// <summary>Flattened composite decoded from a Photoshop document (.psd / .psb).</summary>
        ProjectComposite,
        /// <summary>Preview image stored inside a design document (PSD/AI thumbnail, KRA merged image, Sketch preview).</summary>
        ProjectEmbeddedPreview,
        /// <summary>Document summary without a picture (Lightroom catalog, vector-only AI file).</summary>
        ProjectSummary,
    }

    public sealed class PreviewResult
    {
        public string FilePath { get; set; }
        public PhotoKind Kind { get; set; }
        public PreviewSourceKind Source { get; set; }
        public string SourceLabel { get; set; }
        public string SourceDetail { get; set; }
        public UiLanguage Language { get; set; }

        /// <summary>JPEG bytes to show (embedded camera preview).</summary>
        public byte[] JpegBytes { get; set; }
        /// <summary>RGB24 pixels, top-down.</summary>
        public byte[] RgbPixels { get; set; }
        public int PixelWidth { get; set; }
        public int PixelHeight { get; set; }

        /// <summary>True when the UI should decode <see cref="FilePath"/> itself with WIC.</summary>
        public bool IsOriginalFile { get; set; }
        public int Orientation { get; set; } = 1;
        public bool ApplyOrientation { get; set; }

        /// <summary>Name of the colour profile the preview was converted from (e.g. "Display P3").</summary>
        public string ColorProfileName { get; set; }

        /// <summary>
        /// ICC profile bytes describing the colour space of <see cref="JpegBytes"/> or the original
        /// file the UI decodes with WIC, when that colour space is not sRGB and the UI must convert
        /// it to sRGB for display. Null when no conversion is needed (sRGB or already converted by
        /// the pipeline, e.g. the libheif pixel path).
        /// </summary>
        public byte[] SourceIccProfile { get; set; }

        /// <summary>Set when production of a preview failed.</summary>
        public string ErrorMessage { get; set; }
        /// <summary>Optional note (e.g. why LibRaw / libheif was unavailable).</summary>
        public string Warning { get; set; }
        public long ElapsedMs { get; set; }
        public PhotoMetadata Metadata { get; set; }

        /// <summary>True for design / editing project files (PSD, PSB, AI, LRCAT, KRA, SKETCH).</summary>
        public bool IsProject { get; set; }
        /// <summary>Title shown in the image area when a project file has no picture to preview.</summary>
        public string InfoTitle { get; set; }
        /// <summary>Detail shown in the image area when a project file has no picture to preview.</summary>
        public string InfoDetail { get; set; }

        public bool HasPreview
        {
            get { return JpegBytes != null || RgbPixels != null || IsOriginalFile; }
        }

        public static PreviewResult Failure(string path, string message)
        {
            var kind = PhotoFormats.GetKind(path);
            return new PreviewResult
            {
                FilePath = path,
                Kind = kind,
                Source = PreviewSourceKind.None,
                ErrorMessage = message,
                Metadata = new PhotoMetadata
                {
                    FilePath = path,
                    FileName = Path.GetFileName(path),
                    FormatLabel = PhotoFormats.DescribeKind(kind, path),
                    IsRaw = kind == PhotoKind.Raw,
                    Error = message,
                },
            };
        }
    }

    /// <summary>
    /// Chooses how to draw a photo, following lumen-raw's layered strategy:
    ///
    /// RAW:   camera embedded JPEG (JpgFromRaw, parsed directly, no native dependency)
    ///        -> 16-bit linear RGB DNG reader
    ///        -> Canon CR3 HEVC preview (libde265)
    ///        -> LibRaw 202611 snapshot bridge (Sony ARW6 / Nikon HE / HE★ NEF, half-size)
    ///        -> LibRaw 0.21 embedded thumbnail
    ///        -> LibRaw 0.21 half-size sensor decode
    ///        -> Windows WIC / RAW Image Extension fallback
    /// HEIF:  bundled libheif -> WIC fallback (when Windows codecs are installed)
    /// Other: original file decoded by WIC, EXIF panel on top.
    /// </summary>
    public static class PreviewPipeline
    {
        /// <summary>
        /// Like <see cref="Build"/>, but returns a cached result for a recently viewed, unchanged file:
        /// first the in-memory LRU (<see cref="PreviewCache.Shared"/>), then the persistent disk cache
        /// (<see cref="PreviewDiskCache.Shared"/>). Successful builds populate both. <paramref name="fromCache"/>
        /// is true on a hit.
        /// </summary>
        public static PreviewResult BuildCached(string path, UiLanguage language, CancellationToken cancellationToken,
            out bool fromCache)
        {
            fromCache = false;
            PreviewCache cache = PreviewCache.Shared;
            PreviewResult cached;
            if (cache.TryGet(path, language, out cached))
            {
                fromCache = true;
                return cached;
            }

            PreviewDiskCache disk = PreviewDiskCache.Shared;
            if (disk != null && disk.TryLoad(path, language, out cached))
            {
                cache.Put(path, language, cached);
                fromCache = true;
                return cached;
            }

            var result = Build(path, language, cancellationToken);
            if (result != null && result.HasPreview && string.IsNullOrEmpty(result.ErrorMessage) &&
                !cancellationToken.IsCancellationRequested)
            {
                cache.Put(path, language, result);
                if (disk != null)
                    disk.Save(path, language, result);
            }
            return result;
        }

        public static PreviewResult Build(string path, UiLanguage language = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            language = language ?? UiLanguage.Chinese;
            var watch = Stopwatch.StartNew();
            var kind = PhotoFormats.GetKind(path);
            cancellationToken.ThrowIfCancellationRequested();

            if (PhotoFormats.IsProjectKind(kind))
            {
                var project = ProjectDocuments.Build(path, kind, language, cancellationToken);
                watch.Stop();
                project.ElapsedMs = watch.ElapsedMilliseconds;
                return project;
            }

            PhotoMetadata metadata;
            try
            {
                metadata = ExifReader.Read(path, language);
            }
            catch (Exception ex)
            {
                metadata = new PhotoMetadata
                {
                    FilePath = path,
                    FileName = Path.GetFileName(path),
                    FormatLabel = PhotoFormats.DescribeKind(kind, path),
                    IsRaw = kind == PhotoKind.Raw,
                    Error = ex.Message,
                };
            }

            var result = new PreviewResult
            {
                FilePath = path,
                Kind = kind,
                Language = language,
                Metadata = metadata,
                Orientation = metadata != null ? metadata.Orientation : 1,
            };

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                switch (kind)
                {
                    case PhotoKind.Raw:
                        BuildRaw(path, metadata, result, language, cancellationToken);
                        break;
                    case PhotoKind.Heif:
                    case PhotoKind.Avif:
                        BuildHeif(path, kind, metadata, result, language);
                        break;
                    default:
                        BuildOriginal(metadata, result, language);
                        break;
                }

                if (string.IsNullOrEmpty(result.ErrorMessage))
                    ApplyEncodedColorManagement(path, kind, metadata, result);
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
            }

            watch.Stop();
            result.ElapsedMs = watch.ElapsedMilliseconds;
            return result;
        }

        private static void BuildRaw(string path, PhotoMetadata metadata, PreviewResult result, UiLanguage lang,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string extraRawError = null;

            // 1. Embedded camera JPEG, read straight from the TIFF IFD chain (ARW JpgFromRaw, CR2,
            //    NEF, DNG, RAF, ...). This is also the working path for Sony A7 V (ILCE-7M5) files
            //    that the bundled LibRaw 0.21 does not know.
            var embedded = EmbeddedPreviewExtractor.TryExtract(path);
            if (embedded != null && embedded.Data != null)
            {
                bool smallComparedToFull = metadata != null && metadata.HasDimensions &&
                    (long)embedded.Width * embedded.Height < 0.5 * metadata.Width * metadata.Height;

                result.Source = PreviewSourceKind.EmbeddedJpeg;
                result.SourceLabel = lang.Get(LocKeys.T0091);
                result.SourceDetail = string.Format("{0} · {1} × {2}{3}",
                    DescribeOrigin(embedded.Origin), embedded.Width, embedded.Height,
                    smallComparedToFull
                        ? lang.Get(LocKeys.T0092)
                        : lang.Get(LocKeys.T0093));
                result.JpegBytes = embedded.Data;
                result.PixelWidth = embedded.Width;
                result.PixelHeight = embedded.Height;

                // The embedded JPEG usually has no EXIF orientation of its own (e.g. Canon CR2 and
                // Sony JpgFromRaw are stored in sensor orientation), so combine both tags the same
                // way lumen-raw does: honour the preview's own tag, otherwise the RAW's orientation,
                // ignoring a sideways tag when the preview is already upright.
                int orientation = ResolveEmbeddedOrientation(
                    JpegProbe.GetOrientation(embedded.Data),
                    metadata != null ? metadata.Orientation : 1,
                    embedded.Width, embedded.Height, metadata);
                result.Orientation = orientation;
                result.ApplyOrientation = orientation != 1;
                return;
            }

            // 1b. 16-bit linear RGB DNG (LUMEN RAW exports, linear DNG exports): no embedded JPEG,
            //     decoded directly like lumen-raw's dng.py (linear -> sRGB, ColorMatrix1 primaries).
            cancellationToken.ThrowIfCancellationRequested();
            if (string.Equals(Path.GetExtension(path), ".dng", StringComparison.OrdinalIgnoreCase))
            {
                string linearError;
                var linear = LinearDngReader.TryRead(path, 3840, out linearError);
                if (linear != null)
                {
                    result.Source = PreviewSourceKind.LinearDng;
                    result.SourceLabel = lang.Get(LocKeys.T0094);
                    var detail = string.Format("{0} × {1} · 16-bit RGB → sRGB", linear.SourceWidth, linear.SourceHeight);
                    if (linear.ConvertedPrimaries)
                        detail += lang.Get(LocKeys.T0095);
                    if (linear.Downscaled)
                        detail += string.Format(lang.Get(LocKeys.T0246), linear.Width, linear.Height);
                    result.SourceDetail = detail;
                    result.RgbPixels = linear.RgbPixels;
                    result.PixelWidth = linear.Width;
                    result.PixelHeight = linear.Height;
                    result.Orientation = 1;
                    result.ApplyOrientation = false;
                    return;
                }
            }

            // 1c. Canon CR3 HEVC previews. CR3 files shot with HDR PQ (e.g. EOS R5 Mark II) embed an
            //     HEVC bitstream instead of a JPEG; decode it with the bundled libde265 and tonemap
            //     PQ -> SDR like lumen-raw. CR3 files with a JPEG preview do not match here and go
            //     through the LibRaw layer below.
            if (string.Equals(Path.GetExtension(path), ".cr3", StringComparison.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();
                string hevcError;
                var hevc = Cr3HevcPreview.TryDecode(path, lang, out hevcError);
                if (hevc != null)
                {
                    bool smallComparedToFull = metadata != null && metadata.HasDimensions &&
                        (long)hevc.Width * hevc.Height < 0.5 * metadata.Width * metadata.Height;
                    result.Source = PreviewSourceKind.Cr3Hevc;
                    result.SourceLabel = lang.Get(LocKeys.T0096);
                    result.SourceDetail = string.Format("{0} × {1} · {2} · {3}{4}",
                        hevc.Width, hevc.Height,
                        hevc.HdrPq ? "HDR PQ → SDR" : "SDR",
                        lang.Get(LocKeys.T0097),
                        smallComparedToFull ? lang.Get(LocKeys.T0092) : string.Empty);
                    result.RgbPixels = hevc.RgbPixels;
                    result.PixelWidth = hevc.Width;
                    result.PixelHeight = hevc.Height;
                    int orientation = metadata != null ? metadata.Orientation : 1;
                    result.Orientation = orientation;
                    result.ApplyOrientation = orientation > 1 && orientation <= 8;
                    return;
                }
                if (IsRealLibRawError(hevcError))
                    extraRawError = hevcError;
            }

            // 1d. LibRaw 202611 snapshot bridge: Sony Alpha 7 V compressed RAW 2 / HQ (ARW6) and
            //     Nikon High Efficiency / High Efficiency★ NEF. Only decodes those formats; other
            //     RAW files are rejected quickly and continue to the bundled LibRaw 0.21 layers.
            if (Raw23Decoder.IsCandidate(path))
            {
                cancellationToken.ThrowIfCancellationRequested();
                string raw23Error;
                var raw23 = Raw23Decoder.TryDecode(path, lang, out raw23Error);
                if (raw23 != null)
                {
                    result.Source = PreviewSourceKind.Raw23Sensor;
                    result.SourceLabel = raw23.Source;
                    result.SourceDetail = raw23.Detail;
                    result.RgbPixels = raw23.RgbPixels;
                    result.PixelWidth = raw23.Width;
                    result.PixelHeight = raw23.Height;
                    result.Orientation = 1;
                    result.ApplyOrientation = false;
                    return;
                }
                if (IsRealLibRawError(raw23Error))
                    extraRawError = raw23Error;
            }

            // 2. LibRaw: camera thumbnail, then sensor decode (half size).
            cancellationToken.ThrowIfCancellationRequested();
            string librawThumbError;
            var thumb = LibRawDecoder.TryExtractThumbnail(path, lang, out librawThumbError);
            if (thumb != null)
            {
                result.Source = PreviewSourceKind.LibRawThumbnail;
                result.SourceLabel = thumb.Source;
                result.SourceDetail = thumb.Detail;
                result.PixelWidth = thumb.Width;
                result.PixelHeight = thumb.Height;
                if (thumb.JpegBytes != null)
                {
                    result.JpegBytes = thumb.JpegBytes;
                    int orientation = ResolveEmbeddedOrientation(
                        JpegProbe.GetOrientation(thumb.JpegBytes),
                        metadata != null ? metadata.Orientation : 1,
                        thumb.Width, thumb.Height, metadata);
                    result.Orientation = orientation;
                    result.ApplyOrientation = orientation != 1;
                }
                else
                {
                    result.RgbPixels = thumb.RgbPixels;
                    result.ApplyOrientation = false;
                }
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            string librawSensorError;
            var decoded = LibRawDecoder.TryDecodeSensor(path, true, lang, out librawSensorError);
            if (decoded != null)
            {
                result.Source = PreviewSourceKind.LibRawSensor;
                result.SourceLabel = decoded.Source;
                result.SourceDetail = decoded.Detail;
                result.RgbPixels = decoded.RgbPixels;
                result.PixelWidth = decoded.Width;
                result.PixelHeight = decoded.Height;
                result.Orientation = 1;
                result.ApplyOrientation = false;
                return;
            }

            // 3. Last resort: let the host WIC try the original file. This covers systems with the
            //    Microsoft Raw Image Extension installed and RAW files that are TIFF-readable.
            result.Warning = BuildRawErrorMessage(librawThumbError, librawSensorError, extraRawError, lang);
            result.IsOriginalFile = true;
            result.Source = PreviewSourceKind.OriginalFile;
            result.SourceLabel = lang.Get(LocKeys.T0098);
            result.SourceDetail = metadata != null && metadata.FormatLabel != null ? metadata.FormatLabel : "RAW";
            result.Orientation = 1;
            result.ApplyOrientation = false;
        }

        private static void BuildHeif(string path, PhotoKind kind, PhotoMetadata metadata, PreviewResult result, UiLanguage lang)
        {
            string heifError;
            var decoded = HeifDecoder.Decode(path, lang, out heifError);
            if (decoded != null)
            {
                result.Source = PreviewSourceKind.HeifDecoded;
                result.SourceLabel = lang.Get(LocKeys.T0099);
                result.SourceDetail = string.Format("{0} × {1} · HEVC/AV1", decoded.Width, decoded.Height);
                // HDR HEIC: PQ/HLG primary images were tone-mapped in HeifDecoder; Apple gain map
                // files keep their SDR base and report the gain map metadata.
                if (!string.IsNullOrEmpty(decoded.HdrInfo))
                    AppendSourceDetail(result, decoded.HdrInfo);
                // libheif decodes HEVC to RGB in the image's own primaries (iPhones store
                // Display P3 in the ICC profile). Convert to sRGB here so the UI can show the
                // RGB pixels directly.
                var heifProfile = ResolveEncodedProfile(IccExtractor.TryExtractFromFile(path, kind), metadata);
                if (heifProfile != null)
                {
                    result.ColorProfileName = heifProfile.Description;
                    if (heifProfile.NeedsConversion)
                    {
                        try
                        {
                            heifProfile.ConvertToSrgb(decoded.RgbPixels, decoded.Width, decoded.Height);
                            AppendSourceDetail(result, heifProfile.ShortName + " → sRGB");
                        }
                        catch
                        {
                            // Leave the pixels untouched if conversion fails.
                        }
                    }
                }
                result.RgbPixels = decoded.RgbPixels;
                result.PixelWidth = decoded.Width;
                result.PixelHeight = decoded.Height;
                // libheif applies the container's irot/imir transforms itself.
                result.Orientation = 1;
                result.ApplyOrientation = false;
                return;
            }

            // Fall back to the Windows Imaging Component (HEIF Image Extensions / HEVC codec).
            result.Warning = heifError;
            result.IsOriginalFile = true;
            result.Source = PreviewSourceKind.OriginalFile;
            result.SourceLabel = lang.Get(LocKeys.T0100);
            result.SourceDetail = metadata != null && metadata.FormatLabel != null ? metadata.FormatLabel : "HEIF";
            result.Orientation = 1;
            result.ApplyOrientation = false;
        }

        private static void BuildOriginal(PhotoMetadata metadata, PreviewResult result, UiLanguage lang)
        {
            result.IsOriginalFile = true;
            result.Source = PreviewSourceKind.OriginalFile;
            result.SourceLabel = lang.Get(LocKeys.T0101);
            result.SourceDetail = metadata != null && metadata.FormatLabel != null ? metadata.FormatLabel : lang.Get(LocKeys.T0102);
            result.ApplyOrientation = result.Orientation > 1 && result.Orientation <= 8;
            if (metadata != null)
            {
                result.PixelWidth = metadata.Width;
                result.PixelHeight = metadata.Height;
            }
        }

        /// <summary>
        /// Decides how to rotate an embedded preview (same rules as lumen-raw's thumb_flip /
        /// jpeg_view): the preview's own EXIF orientation wins; otherwise the RAW's orientation is
        /// applied, unless the preview shape already matches the upright picture (some cameras
        /// store the preview upright while still tagging the RAW as rotated).
        /// </summary>
        internal static int ResolveEmbeddedOrientation(int jpegOrientation, int rawOrientation,
            int previewWidth, int previewHeight, PhotoMetadata metadata)
        {
            bool rawSideways = rawOrientation >= 5 && rawOrientation <= 8;
            bool previewShapeKnown = previewWidth > 0 && previewHeight > 0 && previewWidth != previewHeight;
            bool previewPortrait = previewHeight > previewWidth;

            bool uprightPortrait;
            bool uprightKnown = false;
            if (metadata != null && metadata.HasDimensions && metadata.Width != metadata.Height)
            {
                int uprightWidth = rawSideways ? metadata.Height : metadata.Width;
                int uprightHeight = rawSideways ? metadata.Width : metadata.Height;
                uprightPortrait = uprightHeight > uprightWidth;
                uprightKnown = true;
            }
            else
            {
                uprightPortrait = previewPortrait;
            }

            if (jpegOrientation >= 2 && jpegOrientation <= 8)
            {
                bool jpegSideways = jpegOrientation >= 5 && jpegOrientation <= 8;
                if (jpegSideways && previewShapeKnown && uprightKnown && previewPortrait == uprightPortrait)
                    return 1; // preview is already upright despite its sideways tag
                return jpegOrientation;
            }

            if (rawOrientation >= 2 && rawOrientation <= 8)
            {
                if (rawSideways && previewShapeKnown && uprightKnown && previewPortrait == uprightPortrait)
                    return 1; // preview is already upright
                return rawOrientation;
            }

            return 1;
        }

        /// <summary>
        /// Colour management for previews whose pixels are interpreted by the UI: embedded JPEG
        /// previews (RAW) and original files decoded by WIC (JPEG, PNG, TIFF, HEIC fallback...).
        /// The embedded ICC profile wins; when there is none, EXIF ColorSpace = Adobe RGB (or
        /// Interoperability Index R03) selects the built-in Adobe RGB profile. When the pixels are
        /// not sRGB, the ICC bytes are attached to the result so the UI can convert the bitmap to
        /// sRGB before display.
        /// </summary>
        private static void ApplyEncodedColorManagement(string path, PhotoKind kind, PhotoMetadata metadata, PreviewResult result)
        {
            byte[] iccBytes = null;
            if (result.JpegBytes != null)
                iccBytes = IccExtractor.TryExtractFromJpeg(result.JpegBytes);
            else if (result.IsOriginalFile)
                iccBytes = IccExtractor.TryExtractFromFile(path, kind);
            else
                return; // RGB pixels from the pipeline are already sRGB (or converted above)

            var profile = ResolveEncodedProfile(iccBytes, metadata);
            if (profile == null)
                return;
            result.ColorProfileName = profile.Description;
            if (!profile.NeedsConversion || profile.RawBytes == null)
                return;
            result.SourceIccProfile = profile.RawBytes;
            AppendSourceDetail(result, profile.ShortName + " → sRGB");
        }

        private static IccProfile ResolveEncodedProfile(byte[] iccBytes, PhotoMetadata metadata)
        {
            var profile = IccProfile.TryParse(iccBytes);
            if ((profile == null || !profile.IsSupported) && metadata != null && metadata.ExifColorSpaceAdobeRgb)
                return IccProfile.AdobeRgb;
            return profile;
        }

        private static void AppendSourceDetail(PreviewResult result, string part)
        {
            result.SourceDetail = string.IsNullOrEmpty(result.SourceDetail) ? part : result.SourceDetail + " · " + part;
        }

        private static string DescribeOrigin(string origin)
        {
            switch (origin)
            {
                case "JpgFromRaw": return "JpgFromRaw";
                case "PreviewImage": return "PreviewImage";
                case "TIFF JPEG": return "TIFF JPEG Strip";
                case "RAF JPEG": return "RAF JPEG";
                default: return string.IsNullOrEmpty(origin) ? "embedded JPEG" : origin;
            }
        }

        private static string BuildRawErrorMessage(string librawThumbError, string librawSensorError, string extraError, UiLanguage lang)
        {
            var message = lang.Get(LocKeys.T0103);
            bool hasLibraw = false;
            if (IsRealLibRawError(librawThumbError))
            {
                hasLibraw = true;
                message += lang.Get(LocKeys.T0104) + librawThumbError;
            }
            if (IsRealLibRawError(librawSensorError) && !hasLibraw)
                message += lang.Get(LocKeys.T0104) + librawSensorError;
            if (IsRealLibRawError(extraError))
                message += lang.Get(LocKeys.T0104) + extraError;
            return message;
        }

        private static bool IsRealLibRawError(string error)
        {
            if (string.IsNullOrEmpty(error))
                return false;
            // "Windows only" / "仅在 Windows 上可用" is not a LibRaw failure.
            return error.IndexOf("仅在 Windows", StringComparison.Ordinal) < 0 &&
                   error.IndexOf("Windows only", StringComparison.OrdinalIgnoreCase) < 0;
        }
    }
}
