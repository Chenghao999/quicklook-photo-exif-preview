using System;
using System.IO;
using System.Runtime.InteropServices;
using Sdcb.LibRaw;
using Sdcb.LibRaw.Natives;
using L = PhotoExifPreview.Core.Localized;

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
                        _error = L.Pick(language, "LibRaw 仅在 Windows 上可用", "LibRaw is only available on Windows");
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
                        _error = L.Pick(language, "未找到 LibRaw 运行库（libraw/libraw.dll）", "LibRaw runtime not found (libraw/libraw.dll)");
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
                            _error = L.Pick(language,
                                "无法加载 LibRaw 依赖 " + dependency + "（Win32 错误 " + Marshal.GetLastWin32Error() + "）",
                                "Failed to load LibRaw dependency " + dependency + " (Win32 error " + Marshal.GetLastWin32Error() + ")");
                            error = _error;
                            return false;
                        }
                    }

                    if (LoadLibraryW(librawPath) == IntPtr.Zero)
                    {
                        _error = L.Pick(language,
                            "无法加载 LibRaw 运行库（Win32 错误 " + Marshal.GetLastWin32Error() + "；可能需要 x64 版 QuickLook 与 VC++ 2015–2022 x64 运行库）",
                            "Failed to load the LibRaw runtime (Win32 error " + Marshal.GetLastWin32Error() + "; an x64 QuickLook and the VC++ 2015–2022 x64 runtime may be required)");
                        error = _error;
                        return false;
                    }

                    _state = 1;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    _error = L.Pick(language, "LibRaw 初始化失败：", "LibRaw initialization failed: ") + ex.Message;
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
                                            Source = L.Pick(language, "LibRaw 缩略图", "LibRaw thumbnail"),
                                            Detail = L.Pick(language,
                                                string.Format("{0} × {1} · 相机内嵌预览", probeWidth, probeHeight),
                                                string.Format("{0} × {1} · camera embedded preview", probeWidth, probeHeight)),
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
                                            Source = L.Pick(language, "LibRaw 缩略图", "LibRaw thumbnail"),
                                            Detail = L.Pick(language,
                                                string.Format("{0} × {1} · 相机内嵌位图预览", width, height),
                                                string.Format("{0} × {1} · camera embedded bitmap preview", width, height)),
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
                            error = L.Pick(language, "LibRaw 未返回位图", "LibRaw did not return a bitmap");
                            return null;
                        }

                        var rgb = ConvertBitmap(image, out int width, out int height);
                        if (rgb == null)
                        {
                            error = L.Pick(language, "LibRaw 输出为空", "LibRaw returned no pixels");
                            return null;
                        }

                        return new RawDecodedPreview
                        {
                            RgbPixels = rgb,
                            Width = width,
                            Height = height,
                            Source = L.Pick(language, "LibRaw 传感器解码", "LibRaw sensor decode"),
                            Detail = L.Pick(language,
                                string.Format("{0} × {1}{2} · 相机白平衡 · 8-bit sRGB", width, height, halfSize ? " · 半尺寸" : string.Empty),
                                string.Format("{0} × {1}{2} · camera white balance · 8-bit sRGB", width, height, halfSize ? " · half size" : string.Empty)),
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
                    return L.Pick(language, "LibRaw：", "LibRaw: ") + lre.ErrorExplain + " (" + lre.ErrorCode + ")";
                }
                catch
                {
                    return L.Pick(language, "LibRaw 错误 (", "LibRaw error (") + lre.ErrorCode + ")";
                }
            }
            if (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
                return L.Pick(language, "LibRaw 运行库不可用（仅支持 Windows x64）：", "LibRaw runtime unavailable (Windows x64 only): ") + ex.Message;
            return ex.Message;
        }
    }
}
