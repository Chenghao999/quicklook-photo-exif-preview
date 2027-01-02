using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using PhotoPro.Core;

namespace QuickLook.Plugin.PhotoPro
{
    internal static class PreviewSizing
    {
        private const double OuterMargin = 24;
        private const double MaxImageWidth = 1040;
        private const double MaxImageHeight = 700;
        private const double MinImageWidth = 380;
        private const double MaxImageHeightPortrait = 780;
        private const int OrientationProbeBytes = 256 * 1024;

        /// <summary>
        /// QuickLook calls Prepare on the UI thread and expects it to be cheap, so this only probes
        /// the picture dimensions: the RAW embedded JPEG header (~4 ms for a 41 MB ARW) or the WIC
        /// header of a standard image. Full EXIF is read later in the background.
        /// </summary>
        public static Size ProbePreferredSize(string path, double panelWidth)
        {
            double aspect = 0;

            // Design project files (PSD, AI, LRCAT, KRA, SKETCH) are not decoded by WIC in the
            // host; skip probing and use the default aspect so Prepare stays instant.
            if (PhotoFormats.IsProjectKind(PhotoFormats.GetKind(path)))
                return ComputePreferredSize(0, panelWidth);

            try
            {
                var embedded = EmbeddedPreviewExtractor.TryExtract(path);
                if (embedded != null && embedded.Width > 0 && embedded.Height > 0)
                {
                    int width = embedded.Width;
                    int height = embedded.Height;
                    int orientation = embedded.RawOrientation;
                    // CR3 JPEG previews carry no TIFF orientation tag in the PRVW box: read the RAW
                    // orientation from the container's EXIF so a portrait shot gets a portrait window.
                    if (orientation <= 1 && string.Equals(embedded.Origin, "CR3 PRVW", StringComparison.Ordinal))
                    {
                        try
                        {
                            orientation = ExifReader.Read(path, UiLanguage.English).Orientation;
                        }
                        catch
                        {
                            // Keep the preview shape's own aspect.
                        }
                    }
                    // Sideways RAW tag with a landscape preview: the upright picture is portrait
                    // (e.g. Canon CR2/CR3, Sony ARW). If the preview is already portrait it is upright.
                    if (orientation >= 5 && orientation <= 8 && width > height)
                    {
                        int swap = width;
                        width = height;
                        height = swap;
                    }
                    aspect = width / (double)height;
                }
                else
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        // Cameras store portrait JPEGs sideways with EXIF Orientation 5-8 and WIC
                        // reports the stored (landscape) pixel size; read the orientation from the
                        // JPEG header so the window matches the upright picture instead of putting a
                        // portrait photo in a landscape canvas with black bars on both sides.
                        int orientation = ProbeJpegOrientation(stream);
                        stream.Seek(0, SeekOrigin.Begin);

                        // Header-only probe: DelayCreation + CacheOption.None reads dimensions
                        // without decoding pixels, keeping Prepare fast for large photos.
                        var decoder = BitmapDecoder.Create(stream,
                            BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile,
                            BitmapCacheOption.None);
                        if (decoder.Frames.Count > 0)
                        {
                            var frame = decoder.Frames[0];
                            if (frame.PixelWidth > 0 && frame.PixelHeight > 0)
                            {
                                int width = frame.PixelWidth;
                                int height = frame.PixelHeight;
                                if (orientation >= 5 && orientation <= 8)
                                {
                                    int swap = width;
                                    width = height;
                                    height = swap;
                                }
                                aspect = width / (double)height;
                            }
                        }
                    }
                }
            }
            catch
            {
                // Unsupported header (e.g. RAW formats LibRaw handles): use the default aspect.
            }

            return ComputePreferredSize(aspect, panelWidth);
        }

        /// <summary>
        /// Reads the EXIF orientation (1-8) from the first APP1 segment of a JPEG stream; returns 1 for
        /// non-JPEG data or when no orientation tag is present.
        /// </summary>
        private static int ProbeJpegOrientation(Stream stream)
        {
            try
            {
                stream.Seek(0, SeekOrigin.Begin);
                var buffer = new byte[OrientationProbeBytes];
                int total = 0;
                while (total < buffer.Length)
                {
                    int read = stream.Read(buffer, total, buffer.Length - total);
                    if (read <= 0)
                        break;
                    total += read;
                }
                if (total < 4 || buffer[0] != 0xFF || buffer[1] != 0xD8)
                    return 1;
                return JpegProbe.GetOrientation(buffer, total);
            }
            catch
            {
                return 1;
            }
        }

        public static Size ComputePreferredSize(double aspect, double panelWidth)
        {
            if (aspect <= 0 || double.IsNaN(aspect) || double.IsInfinity(aspect) || aspect < 0.2 || aspect > 6.0)
                aspect = 1.5; // 3:2 default, typical for Sony full-frame

            double imageHeight = MaxImageHeight;
            double imageWidth = imageHeight * aspect;
            if (imageWidth > MaxImageWidth)
            {
                imageWidth = MaxImageWidth;
                imageHeight = imageWidth / aspect;
            }
            if (imageWidth < MinImageWidth)
            {
                imageWidth = MinImageWidth;
                imageHeight = imageWidth / aspect;
            }
            if (imageHeight > MaxImageHeightPortrait)
            {
                imageHeight = MaxImageHeightPortrait;
                imageWidth = imageHeight * aspect;
            }

            double width = Math.Max(720, imageWidth + panelWidth + OuterMargin * 2);
            double height = Math.Max(460, imageHeight + OuterMargin * 2);
            return new Size(Math.Round(width), Math.Round(height));
        }
    }
}
