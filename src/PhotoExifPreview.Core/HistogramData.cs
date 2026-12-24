using System;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Lightweight luminance / RGB histogram (256 bins per channel) sampled from a preview bitmap.
    /// The computation is pure managed code so it can run on the background preview task and be
    /// unit-tested without WPF.
    /// </summary>
    public sealed class HistogramData
    {
        public const int BinCount = 256;
        /// <summary>Maximum number of pixels sampled (uniformly across the image).</summary>
        public const int DefaultMaxSamples = 200000;

        private HistogramData(int[] red, int[] green, int[] blue, int[] luminance, int sampleCount)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Luminance = luminance;
            SampleCount = sampleCount;
        }

        public int[] Red { get; }
        public int[] Green { get; }
        public int[] Blue { get; }
        public int[] Luminance { get; }
        public int SampleCount { get; }

        /// <summary>
        /// Samples a BGRA32 (or BGR32 when <paramref name="bytesPerPixel"/>=3) buffer. Rows are
        /// separated by <paramref name="stride"/> bytes. Large images are sampled on a regular grid
        /// so at most about <paramref name="maxSamples"/> pixels are inspected.
        /// </summary>
        public static HistogramData FromBgra(byte[] pixels, int width, int height, int stride,
            int bytesPerPixel = 4, int maxSamples = DefaultMaxSamples)
        {
            if (pixels == null)
                throw new ArgumentNullException("pixels");
            if (width <= 0 || height <= 0)
                throw new ArgumentOutOfRangeException("width");
            if (bytesPerPixel != 3 && bytesPerPixel != 4)
                throw new ArgumentOutOfRangeException("bytesPerPixel");
            if (stride < width * bytesPerPixel)
                throw new ArgumentOutOfRangeException("stride");
            long required = (long)stride * (height - 1) + (long)width * bytesPerPixel;
            if (pixels.Length < required)
                throw new ArgumentException("Pixel buffer is too small.", "pixels");

            if (maxSamples <= 0)
                maxSamples = DefaultMaxSamples;
            double total = (double)width * height;
            int step = total <= maxSamples ? 1 : (int)Math.Ceiling(Math.Sqrt(total / maxSamples));
            if (step < 1)
                step = 1;

            var red = new int[BinCount];
            var green = new int[BinCount];
            var blue = new int[BinCount];
            var luminance = new int[BinCount];
            int sampled = 0;
            for (int y = step / 2; y < height; y += step)
            {
                int row = y * stride;
                for (int x = step / 2; x < width; x += step)
                {
                    int offset = row + x * bytesPerPixel;
                    int b = pixels[offset];
                    int g = pixels[offset + 1];
                    int r = pixels[offset + 2];
                    red[r]++;
                    green[g]++;
                    blue[b]++;
                    int luma = (54 * r + 183 * g + 19 * b) >> 8; // Rec.709 approximation
                    if (luma > 255) luma = 255;
                    luminance[luma]++;
                    sampled++;
                }
            }
            if (sampled == 0)
            {
                // Very small images with a large step: always sample at least the top-left pixel.
                int offset = 0;
                int b = pixels[offset];
                int g = pixels[offset + 1];
                int r = pixels[offset + 2];
                red[r]++;
                green[g]++;
                blue[b]++;
                int luma = (54 * r + 183 * g + 19 * b) >> 8;
                if (luma > 255) luma = 255;
                luminance[luma]++;
                sampled = 1;
            }
            return new HistogramData(red, green, blue, luminance, sampled);
        }

        /// <summary>Largest value across all RGB and luminance bins (used to normalise drawing).</summary>
        public int MaxValue
        {
            get
            {
                int max = 0;
                for (int i = 0; i < BinCount; i++)
                {
                    if (Red[i] > max) max = Red[i];
                    if (Green[i] > max) max = Green[i];
                    if (Blue[i] > max) max = Blue[i];
                    if (Luminance[i] > max) max = Luminance[i];
                }
                return max;
            }
        }
    }
}
