using System;
using System.IO;
using System.Runtime.InteropServices;
using Sdcb.LibRaw;
using Sdcb.LibRaw.Natives;

namespace PhotoExifPreview.Core
{
    public sealed class RawDecodedPreview
    {
        public byte[] JpegBytes { get; set; }
        /// <summary>RGB24, top-down (r, g, b per pixel).</summary>
        public byte[] RgbPixels { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string Source { get; set; }
        public string Detail { get; set; }
    }

    /// <summary>
    /// Loads the bundled LibRaw runtime (libraw/libraw.dll + its codec dependencies) from the
    /// plugin folder. Windows only; on other platforms / architectures LibRaw is reported unavailable
    /// and the pipeline falls back to the embedded JPEG preview.
    /// </summary>
    public static class LibRawNative
    {
        private static readonly object Gate = new object();
        private static int _state; // 0 = not tried, 1 = ready, -1 = unavailable
        private static string _error;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        public static bool IsWindows
        {
            get { return Environment.OSVersion.Platform == PlatformID.Win32NT; }
        }

        public static bool EnsureLoaded(UiLanguage language, out string error)
        {
            lock (Gate)
            {
                if (_state == 1)
                {
                    error = null;
                    return true;
                }
                if (_state == -1)
                {
                    error = _error;
                    return false;
                }

                _state = -1;
                try
                {
                    if (!IsWindows)
                    {
                        _error = language.Get(LocKeys.T0081);
                        error = _error;
                        return false;
                    }

                    string baseDir = Path.GetDirectoryName(typeof(LibRawNative).Assembly.Location) ?? ".";
                    // PHOTOEXIF_LIBRAW_DIR lets the CLI use the native folder from an extracted
                    // .qlplugin package during Windows-side verification.
                    string libDir = Environment.GetEnvironmentVariable("PHOTOEXIF_LIBRAW_DIR");
                    if (string.IsNullOrEmpty(libDir))
                        libDir = Path.Combine(baseDir, "libraw");
                    string librawPath = Path.Combine(libDir, "libraw.dll");
                    if (!File.Exists(librawPath))
                    {
                        _error = language.Get(LocKeys.T0082);
                        error = _error;
                        return false;
                    }

                    // Dependencies first. raw_r.dll ships as libraw.dll so that Sdcb.LibRaw's
                    // DllImport("libraw.dll") binds to this preloaded module.
                    var dependencies = new[] { "jpeg8.dll", "lcms2.dll", "zlib1.dll" };
                    foreach (var dependency in dependencies)
                    {
                        string path = Path.Combine(libDir, dependency);
                        if (File.Exists(path) && LoadLibraryW(path) == IntPtr.Zero)
                        {
                            _error = string.Format(language.Get(LocKeys.T0240), dependency, Marshal.GetLastWin32Error());
                            error = _error;
                            return false;
                        }
                    }

                    if (LoadLibraryW(librawPath) == IntPtr.Zero)
                    {
                        _error = string.Format(language.Get(LocKeys.T0241), Marshal.GetLastWin32Error());
                        error = _error;
                        return false;
                    }

                    _state = 1;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    _error = language.Get(LocKeys.T0083) + ex.Message;
                    error = _error;
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// LibRaw backed RAW decoding, adapted from lumen-raw's approach:
    ///   1. camera-rendered thumbnail embedded in the RAW (fast, camera colours),
    ///   2. half-size sensor decode with camera white balance as a last resort.
    /// </summary>
    public static class LibRawDecoder
    {
        public static RawDecodedPreview TryExtractThumbnail(string path, UiLanguage language, out string error)
        {
            error = null;
            if (!LibRawNative.EnsureLoaded(language, out error))
                return null;

            try
            {
                using (var raw = RawContext.OpenFile(path))
                {
                    RawDecodedPreview best = null;
                    long bestArea = -1;

                    // LibRaw can expose several thumbnails; keep the largest one.
                    for (int index = 0; index < 4; index++)
                    {
                        try
                        {
                            using (var thumb = raw.ExportThumbnail(index))
                            {
                                if (thumb.ImageType == ProcessedImageType.Jpeg)
                                {
                                    if (thumb.DataSize <= 3)
                                        continue;
                                    var bytes = thumb.AsSpan<byte>().Slice(0, thumb.DataSize).ToArray();
                                    if (!JpegProbe.IsJpeg(bytes, 0, bytes.Length))
                                        continue;

                                    int width = Math.Max(0, thumb.Width);
                                    int height = Math.Max(0, thumb.Height);
                                    if (!JpegProbe.TryGetSize(bytes, out int probeWidth, out int probeHeight))
                                    {
                                        probeWidth = width;
                                        probeHeight = height;
                                    }

                                    long area = (long)probeWidth * probeHeight;
                                    if (area > bestArea)
                                    {
                                        bestArea = area;
                                        best = new RawDecodedPreview
                                        {
                                            JpegBytes = bytes,
                                            Width = probeWidth,
                                            Height = probeHeight,
                                            Source = language.Get(LocKeys.T0084),
                                            Detail = string.Format(language.Get(LocKeys.T0242), probeWidth, probeHeight),
                                        };
                                    }
                                }
                                else if (thumb.ImageType == ProcessedImageType.Bitmap)
                                {
                                    var rgb = ConvertBitmap(thumb, out int width, out int height);
                                    long area = (long)width * height;
                                    if (rgb != null && area > bestArea)
                                    {
                                        bestArea = area;
                                        best = new RawDecodedPreview
                                        {
                                            RgbPixels = rgb,
                                            Width = width,
                                            Height = height,
                                            Source = language.Get(LocKeys.T0084),
                                            Detail = string.Format(language.Get(LocKeys.T0243), width, height),
                                        };
                                    }
                                }
                            }
                        }
                        catch (LibRawException)
                        {
                            // No thumbnail with this index (or no thumbnail at all).
                            break;
                        }
                        catch (ArgumentOutOfRangeException)
                        {
                            break;
                        }
                    }

                    return best;
                }
            }
            catch (Exception ex)
            {
                error = Describe(ex, language);
                return null;
            }
        }

        public static RawDecodedPreview TryDecodeSensor(string path, bool halfSize, UiLanguage language, out string error)
        {
            error = null;
            if (!LibRawNative.EnsureLoaded(language, out error))
                return null;

            try
            {
                using (var raw = RawContext.OpenFile(path))
                {
                    raw.Unpack();
                    raw.DcrawProcess(c =>
                    {
                        c.HalfSize = halfSize;
                        c.UseCameraWb = true;
                        c.OutputBps = 8;
                        c.OutputTiff = false;
                        c.OutputColor = LibRawColorSpace.SRGB;
                    });

                    using (var image = raw.MakeDcrawMemoryImage())
                    {
                        if (image.ImageType != ProcessedImageType.Bitmap)
                        {
                            error = language.Get(LocKeys.T0085);
                            return null;
                        }

                        var rgb = ConvertBitmap(image, out int width, out int height);
                        if (rgb == null)
                        {
                            error = language.Get(LocKeys.T0086);
                            return null;
                        }

                        return new RawDecodedPreview
                        {
                            RgbPixels = rgb,
                            Width = width,
                            Height = height,
                            Source = language.Get(LocKeys.T0087),
                            Detail = string.Format(language.Get(LocKeys.T0244), width, height, halfSize ? language.Get(LocKeys.T0245) : string.Empty),
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                error = Describe(ex, language);
                return null;
            }
        }

        private static byte[] ConvertBitmap(ProcessedImage image, out int width, out int height)
        {
            width = image.Width;
            height = image.Height;
            if (width <= 0 || height <= 0 || image.DataSize <= 0)
                return null;

            int channels = Math.Max(1, image.Channels);
            int pixelCount = width * height;
            int sourceSize = image.DataSize;
            var source = image.AsSpan<byte>();
            if (source.Length < sourceSize)
                sourceSize = source.Length;

            var rgb = new byte[pixelCount * 3];
            if (channels == 3)
            {
                int n = Math.Min(sourceSize, rgb.Length);
                source.Slice(0, n).CopyTo(rgb);
            }
            else if (channels == 4)
            {
                int n = Math.Min(pixelCount, sourceSize / 4);
                for (int i = 0; i < n; i++)
                {
                    rgb[i * 3] = source[i * 4];
                    rgb[i * 3 + 1] = source[i * 4 + 1];
                    rgb[i * 3 + 2] = source[i * 4 + 2];
                }
            }
            else if (channels == 1)
            {
                int n = Math.Min(pixelCount, sourceSize);
                for (int i = 0; i < n; i++)
                {
                    byte v = source[i];
                    rgb[i * 3] = v;
                    rgb[i * 3 + 1] = v;
                    rgb[i * 3 + 2] = v;
                }
            }
            else
            {
                return null;
            }

            return rgb;
        }

        private static string Describe(Exception ex, UiLanguage language)
        {
            if (ex is LibRawException lre)
            {
                try
                {
                    return language.Get(LocKeys.T0088) + lre.ErrorExplain + " (" + lre.ErrorCode + ")";
                }
                catch
                {
                    return language.Get(LocKeys.T0089) + lre.ErrorCode + ")";
                }
            }
            if (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
                return language.Get(LocKeys.T0090) + ex.Message;
            return ex.Message;
        }
    }
}
