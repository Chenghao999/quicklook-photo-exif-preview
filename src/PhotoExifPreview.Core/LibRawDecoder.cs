using System;
using System.IO;
using System.Runtime.InteropServices;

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
    /// Loads the self-built LibRaw 202611 bridge (libraw23/raw23_bridge.dll). It provides the
    /// generic LibRaw entry points (open / thumbnail / half-size sensor decode) as well as the
    /// ARW6 / Nikon HE decoder used by <see cref="Raw23Decoder"/>. Windows only; on other platforms
    /// LibRaw is reported unavailable and the pipeline falls back to the embedded JPEG preview.
    /// </summary>
    public static class LibRawNative
    {
        private static readonly object Gate = new object();
        private static int _state; // 0 = not tried, 1 = ready, -1 = unavailable
        private static string _error;

        public static bool IsWindows
        {
            get { return NativeLibraryLoader.IsWindows; }
        }

        public static bool EnsureLoaded(UiLanguage language, out string error)
        {
            return NativeLibraryLoader.EnsureLoaded(Gate, ref _state, ref _error, typeof(LibRawNative),
                "PHOTOEXIF_RAW23_DIR", "libraw23", "raw23_bridge.dll", null,
                LocKeys.T0081, LocKeys.T0106, LocKeys.T0106, LocKeys.T0247, LocKeys.T0083, language, out error);
        }
    }

    /// <summary>
    /// LibRaw (202611 snapshot, self-built bridge) backed RAW decoding, adapted from lumen-raw's approach:
    ///   1. camera-rendered thumbnail embedded in the RAW (fast, camera colours),
    ///   2. half-size sensor decode with camera white balance as a last resort.
    /// </summary>
    public static class LibRawDecoder
    {
        private const string Dll = "raw23_bridge.dll";
        private const string LibJpeg = "raw23_bridge.dll";

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_generic_open")]
        private static extern IntPtr raw23_generic_open([MarshalAs(UnmanagedType.LPWStr)] string path);

        [DllImport(LibJpeg, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_thumb")]
        private static extern int raw23_thumb(IntPtr handle, int index, out int width, out int height,
            out int isJpeg, out int colors, out IntPtr data, out uint length);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_decode_half")]
        private static extern int raw23_decode_half(IntPtr handle, out int width, out int height,
            out int colors, out int bits);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_copy_pixels")]
        private static extern int raw23_copy_pixels(IntPtr handle, [In, Out] byte[] dest, UIntPtr bytes);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_close")]
        private static extern void raw23_close(IntPtr handle);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_strerror")]
        private static extern IntPtr raw23_strerror(int code);

        public static RawDecodedPreview TryExtractThumbnail(string path, UiLanguage language, out string error)
        {
            error = null;
            if (!LibRawNative.EnsureLoaded(language, out error))
                return null;

            IntPtr raw = IntPtr.Zero;
            try
            {
                raw = raw23_generic_open(path);
                if (raw == IntPtr.Zero)
                {
                    error = DescribeCode(-1, language);
                    return null;
                }

                RawDecodedPreview best = null;
                long bestArea = -1;

                // LibRaw can expose several thumbnails; keep the largest one.
                for (int index = 0; index < 4; index++)
                {
                    int width, height, isJpeg, colors;
                    IntPtr data;
                    uint length;
                    int rc = raw23_thumb(raw, index, out width, out height, out isJpeg, out colors, out data, out length);
                    if (rc != 0 || data == IntPtr.Zero || length == 0)
                        break;

                    if (isJpeg != 0)
                    {
                        if (length <= 3 || length > int.MaxValue)
                            continue;
                        var bytes = new byte[length];
                        Marshal.Copy(data, bytes, 0, (int)length);
                        if (!JpegProbe.IsJpeg(bytes, 0, bytes.Length))
                            continue;

                        int jpegWidth = Math.Max(0, width);
                        int jpegHeight = Math.Max(0, height);
                        if (!JpegProbe.TryGetSize(bytes, out int probeWidth, out int probeHeight))
                        {
                            probeWidth = jpegWidth;
                            probeHeight = jpegHeight;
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
                    else
                    {
                        var rgb = ConvertBitmap(data, (int)Math.Min(length, int.MaxValue), width, height, colors);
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

                return best;
            }
            catch (Exception ex)
            {
                error = Describe(ex, language);
                return null;
            }
            finally
            {
                if (raw != IntPtr.Zero)
                {
                    try { raw23_close(raw); } catch { /* ignore */ }
                }
            }
        }

        public static RawDecodedPreview TryDecodeSensor(string path, bool halfSize, UiLanguage language, out string error)
        {
            error = null;
            if (!LibRawNative.EnsureLoaded(language, out error))
                return null;

            IntPtr raw = IntPtr.Zero;
            try
            {
                raw = raw23_generic_open(path);
                if (raw == IntPtr.Zero)
                {
                    error = DescribeCode(-1, language);
                    return null;
                }

                int width, height, colors, bits;
                int rc = raw23_decode_half(raw, out width, out height, out colors, out bits);
                if (rc != 0)
                {
                    error = DescribeCode(rc, language);
                    return null;
                }
                if (colors != 3 || bits != 8 || width <= 0 || height <= 0 || (long)width * height * 3 > int.MaxValue)
                {
                    error = language.Get(LocKeys.T0086);
                    return null;
                }

                var rgb = new byte[width * height * 3];
                if (raw23_copy_pixels(raw, rgb, (UIntPtr)(ulong)rgb.Length) != 0)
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
                    Detail = string.Format(language.Get(LocKeys.T0244), width, height,
                        halfSize ? language.Get(LocKeys.T0245) : string.Empty),
                };
            }
            catch (Exception ex)
            {
                error = Describe(ex, language);
                return null;
            }
            finally
            {
                if (raw != IntPtr.Zero)
                {
                    try { raw23_close(raw); } catch { /* ignore */ }
                }
            }
        }

        private static byte[] ConvertBitmap(IntPtr data, int dataSize, int width, int height, int channels)
        {
            if (data == IntPtr.Zero || width <= 0 || height <= 0 || dataSize <= 0)
                return null;
            channels = Math.Max(1, channels);
            long pixelCount = (long)width * height;
            if (pixelCount > int.MaxValue / 3)
                return null;

            var source = new byte[dataSize];
            Marshal.Copy(data, source, 0, dataSize);
            var rgb = new byte[pixelCount * 3];
            if (channels == 3)
            {
                int n = Math.Min(dataSize, rgb.Length);
                Array.Copy(source, rgb, n);
            }
            else if (channels == 4)
            {
                long n = Math.Min(pixelCount, dataSize / 4);
                for (long i = 0; i < n; i++)
                {
                    rgb[i * 3] = source[i * 4];
                    rgb[i * 3 + 1] = source[i * 4 + 1];
                    rgb[i * 3 + 2] = source[i * 4 + 2];
                }
            }
            else if (channels == 1)
            {
                long n = Math.Min(pixelCount, dataSize);
                for (long i = 0; i < n; i++)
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

        private static string DescribeCode(int code, UiLanguage language)
        {
            try
            {
                IntPtr messagePtr = raw23_strerror(code);
                string message = messagePtr != IntPtr.Zero ? Marshal.PtrToStringAnsi(messagePtr) : null;
                if (!string.IsNullOrEmpty(message))
                    return language.Get(LocKeys.T0088) + message + " (" + code + ")";
            }
            catch
            {
                // fall through to the generic code-only message
            }
            return language.Get(LocKeys.T0089) + code + ")";
        }

        private static string Describe(Exception ex, UiLanguage language)
        {
            if (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
                return language.Get(LocKeys.T0090) + ex.Message;
            return ex.Message;
        }
    }
}
