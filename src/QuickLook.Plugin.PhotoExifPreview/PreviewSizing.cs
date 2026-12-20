using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using PhotoExifPreview.Core;

namespace QuickLook.Plugin.PhotoExifPreview
{
    internal static class PreviewSizing
    {
        private const double OuterMargin = 24;
        private const double MaxImageWidth = 1040;
        private const double MaxImageHeight = 700;
        private const double MinImageWidth = 380;
        private const double MaxImageHeightPortrait = 780;

        /// <summary>
        /// QuickLook calls Prepare on the UI thread and expects it to be cheap, so this only probes
        /// the picture dimensions: the RAW embedded JPEG header (~4 ms for a 41 MB ARW) or the WIC
        /// header of a standard image. Full EXIF is read later in the background.
        /// </summary>
        public static Size ProbePreferredSize(string path, double panelWidth)
        {
            double aspect = 0;

            try
            {
                var embedded = EmbeddedPreviewExtractor.TryExtract(path);
                if (embedded != null && embedded.Width > 0 && embedded.Height > 0)
                {
                    int width = embedded.Width;
                    int height = embedded.Height;
                    // Sideways RAW tag with a landscape preview: the upright picture is portrait
                    // (e.g. Canon CR2). If the preview is already portrait it is upright.
                    if (embedded.RawOrientation >= 5 && embedded.RawOrientation <= 8 && width > height)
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
                        // Header-only probe: DelayCreation + CacheOption.None reads dimensions
                        // without decoding pixels, keeping Prepare fast for large photos.
                        var decoder = BitmapDecoder.Create(stream,
                            BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile,
                            BitmapCacheOption.None);
                        if (decoder.Frames.Count > 0)
                        {
                            var frame = decoder.Frames[0];
                            if (frame.PixelWidth > 0 && frame.PixelHeight > 0)
                                aspect = frame.PixelWidth / (double)frame.PixelHeight;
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
