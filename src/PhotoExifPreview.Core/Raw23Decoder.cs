using System;
using System.IO;
using System.Runtime.InteropServices;
using L = PhotoExifPreview.Core.Localized;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Loads the bundled LibRaw 202611 bridge (libraw23/raw23_bridge.dll), built from the official
    /// LibRaw 202611 snapshot source (commit a9a14b1970d1) together with tools/raw23/raw23_bridge.cpp
    /// by .github/workflows/raw23.yml. It exposes a tiny C ABI over the snapshot's LibRaw (whose ABI
    /// is incompatible with the 0.21 wrapper used by <see cref="LibRawDecoder"/>) for Sony ARW6
    /// (Alpha 7 V compressed RAW 2 / HQ) and Nikon High Efficiency / High Efficiency★ NEF sensor
    /// data. Windows x64 only.
    /// </summary>
    public static class Raw23Native
    {
        private static readonly object Gate = new object();
        private static int _state; // 0 = not tried, 1 = ready, -1 = unavailable
        private static string _error;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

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
                    if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                    {
                        _error = L.Pick(language, "LibRaw 202611 仅在 Windows 上可用", "LibRaw 202611 is only available on Windows");
                        error = _error;
                        return false;
                    }

                    string baseDir = Path.GetDirectoryName(typeof(Raw23Native).Assembly.Location) ?? ".";
                    string dir = Environment.GetEnvironmentVariable("PHOTOEXIF_RAW23_DIR");
                    if (string.IsNullOrEmpty(dir))
                        dir = Path.Combine(baseDir, "libraw23");
                    string bridgePath = Path.Combine(dir, "raw23_bridge.dll");
                    if (!File.Exists(bridgePath))
                    {
                        _error = L.Pick(language, "未找到 LibRaw 202611 运行库（libraw23/raw23_bridge.dll）", "LibRaw 202611 runtime not found (libraw23/raw23_bridge.dll)");
                        error = _error;
                        return false;
                    }

                    if (LoadLibraryW(bridgePath) == IntPtr.Zero)
                    {
                        _error = L.Pick(language,
                            "无法加载 LibRaw 202611 运行库（Win32 错误 " + Marshal.GetLastWin32Error() + "；可能需要 x64 版 QuickLook 与 VC++ 2015–2022 x64 运行库）",
                            "Failed to load the LibRaw 202611 runtime (Win32 error " + Marshal.GetLastWin32Error() + "; an x64 QuickLook and the VC++ 2015–2022 x64 runtime may be required)");
                        error = _error;
                        return false;
                    }

                    _state = 1;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    _error = L.Pick(language, "LibRaw 202611 初始化失败：", "LibRaw 202611 initialization failed: ") + ex.Message;
                    error = _error;
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// LibRaw 202611 snapshot sensor decode (half size) for Sony ARW6 (Alpha 7 V compressed RAW 2 /
    /// HQ) and Nikon High Efficiency / High Efficiency★ NEF files. The bridge returns linear,
    /// white-balanced camera RGB (16-bit); <see cref="ConvertLinearCameraToSrgb"/> applies the
    /// camera matrix the same way LibRaw / lumen-raw do and encodes sRGB.
    /// </summary>
    public static class Raw23Decoder
    {
        private const string Dll = "raw23_bridge.dll";

        [StructLayout(LayoutKind.Sequential)]
        private struct Raw23Frame
        {
            public int width;
            public int height;
            public int left;
            public int top;
            public int flip;
            public int crop_left;
            public int crop_top;
            public int crop_width;
            public int crop_height;
            public int cols;
            public int rows;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
            public float[] gains;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 12)]
            public float[] xyz;
        }

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_open")]
        private static extern IntPtr raw23_open([MarshalAs(UnmanagedType.LPWStr)] string path, int sony, int half, ref Raw23Frame frame);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_pixels")]
        private static extern int raw23_pixels(IntPtr raw, [In, Out] byte[] dest, UIntPtr bytes);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "raw23_close")]
        private static extern void raw23_close(IntPtr raw);

        // Linear sRGB -> XYZ (D65), the output-space matrix LibRaw normalises its camera matrix against.
        private static readonly double[] SrgbToXyz =
        {
            0.4124564, 0.3575761, 0.1804375,
            0.2126729, 0.7151522, 0.0721750,
            0.0193339, 0.1191920, 0.9503041,
        };

        private const int EncodeTableSize = 16384;
        private static readonly byte[] EncodeTable = BuildEncodeTable();

        /// <summary>True for extensions the bridge can possibly decode (Sony ARW, Nikon NEF/NRW).</summary>
        public static bool IsCandidate(string path)
        {
            string ext = Path.GetExtension(path) ?? string.Empty;
            return ext.Equals(".arw", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".nef", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".nrw", StringComparison.OrdinalIgnoreCase);
        }

        public static RawDecodedPreview TryDecode(string path, UiLanguage language, out string error)
        {
            error = null;
            if (!Raw23Native.EnsureLoaded(language, out error))
                return null;

            IntPtr handle = IntPtr.Zero;
            try
            {
                int sony = string.Equals(Path.GetExtension(path), ".arw", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                var frame = new Raw23Frame
                {
                    gains = new float[4],
                    xyz = new float[12],
                };
                handle = raw23_open(path, sony, 1, ref frame);
                if (handle == IntPtr.Zero)
                {
                    error = L.Pick(language,
                        "LibRaw 202611：不是受支持的 ARW6 / 尼康高效率 NEF，或解码失败",
                        "LibRaw 202611: not a supported ARW6 / Nikon HE NEF, or decoding failed");
                    return null;
                }

                int cols = frame.cols;
                int rows = frame.rows;
                if (cols <= 0 || rows <= 0 || (long)cols * rows > 80L * 1000 * 1000)
                {
                    error = L.Pick(language, "LibRaw 202611 返回的尺寸无效", "LibRaw 202611 returned invalid dimensions");
                    return null;
                }

                long byteCount = (long)cols * rows * 6; // 3 channels x 16-bit
                if (byteCount > int.MaxValue)
                {
                    error = L.Pick(language, "LibRaw 202611 返回的图像过大", "LibRaw 202611 returned an oversized image");
                    return null;
                }
                var pixels = new byte[(int)byteCount];
                int rc = raw23_pixels(handle, pixels, (UIntPtr)(ulong)byteCount);
                if (rc != 0)
                {
                    error = L.Pick(language, "LibRaw 202611：读取像素失败", "LibRaw 202611: failed to read pixels");
                    return null;
                }

                var rgb = ConvertLinearCameraToSrgb(pixels, cols, rows, frame.xyz);
                if (rgb == null)
                {
                    error = L.Pick(language, "LibRaw 202611：缺少相机色彩矩阵，无法转换到 sRGB", "LibRaw 202611: missing camera colour matrix; cannot convert to sRGB");
                    return null;
                }

                return new RawDecodedPreview
                {
                    RgbPixels = rgb,
                    Width = cols,
                    Height = rows,
                    Source = L.Pick(language, "LibRaw 202611 传感器解码", "LibRaw 202611 sensor decode"),
                    Detail = L.Pick(language,
                        string.Format("{0} × {1} · 半尺寸 · 相机白平衡 · 8-bit sRGB", cols, rows),
                        string.Format("{0} × {1} · half size · camera white balance · 8-bit sRGB", cols, rows)),
                };
            }
            catch (Exception ex)
            {
                if (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
                    error = L.Pick(language, "LibRaw 202611 运行库不可用（仅支持 Windows x64）：", "LibRaw 202611 runtime unavailable (Windows x64 only): ") + ex.Message;
                else
                    error = ex.Message;
                return null;
            }
            finally
            {
                if (handle != IntPtr.Zero)
                {
                    try { raw23_close(handle); } catch { /* ignore */ }
                }
            }
        }

        /// <summary>
        /// Converts 16-bit linear, white-balanced camera RGB (RGB16 little-endian, as produced by
        /// the bridge with use_camera_wb=1, output_color=raw, gamma 1.0) to 8-bit sRGB using
        /// frame.xyz (camera matrix). The matrix is normalised row-wise so white maps to white and
        /// inverted exactly like lumen-raw's camera_to_srgb / LibRaw's cam_xyz_coeff.
        /// Returns null when the matrix is missing or singular.
        /// </summary>
        public static byte[] ConvertLinearCameraToSrgb(byte[] source, int cols, int rows, float[] xyz)
        {
            if (source == null || xyz == null || xyz.Length < 9 || cols <= 0 || rows <= 0)
                return null;
            long pixelCount = (long)cols * rows;
            if (pixelCount > int.MaxValue / 3 || source.Length < pixelCount * 6)
                return null;

            var cam = new double[9];
            bool any = false;
            for (int i = 0; i < 9; i++)
            {
                double v = xyz[i];
                if (double.IsNaN(v) || double.IsInfinity(v))
                    return null;
                cam[i] = v;
                if (Math.Abs(v) > 1e-12)
                    any = true;
            }
            if (!any)
                return null;

            double[] m = Multiply(cam, SrgbToXyz);
            for (int r = 0; r < 3; r++)
            {
                double sum = m[r * 3] + m[r * 3 + 1] + m[r * 3 + 2];
                if (double.IsNaN(sum) || Math.Abs(sum) < 1e-12)
                    return null;
                m[r * 3] /= sum;
                m[r * 3 + 1] /= sum;
                m[r * 3 + 2] /= sum;
            }

            double[] inv;
            if (!TryInvert(m, out inv))
                return null;

            // Fold the 16-bit -> 0..1 scale into the matrix coefficients.
            var c0 = (float)(inv[0] / 65535.0);
            var c1 = (float)(inv[1] / 65535.0);
            var c2 = (float)(inv[2] / 65535.0);
            var c3 = (float)(inv[3] / 65535.0);
            var c4 = (float)(inv[4] / 65535.0);
            var c5 = (float)(inv[5] / 65535.0);
            var c6 = (float)(inv[6] / 65535.0);
            var c7 = (float)(inv[7] / 65535.0);
            var c8 = (float)(inv[8] / 65535.0);

            int count = (int)pixelCount;
            var result = new byte[count * 3];
            for (int p = 0, s = 0, d = 0; p < count; p++, s += 6, d += 3)
            {
                float r = source[s] | (source[s + 1] << 8);
                float g = source[s + 2] | (source[s + 3] << 8);
                float b = source[s + 4] | (source[s + 5] << 8);
                float sr = r * c0 + g * c1 + b * c2;
                float sg = r * c3 + g * c4 + b * c5;
                float sb = r * c6 + g * c7 + b * c8;
                result[d] = Encode(sr);
                result[d + 1] = Encode(sg);
                result[d + 2] = Encode(sb);
            }
            return result;
        }

        private static byte Encode(float linear)
        {
            if (float.IsNaN(linear) || linear <= 0f)
                return EncodeTable[0];
            if (linear >= 1f)
                return EncodeTable[EncodeTableSize];
            int index = (int)(linear * EncodeTableSize + 0.5f);
            if (index < 0) index = 0;
            else if (index > EncodeTableSize) index = EncodeTableSize;
            return EncodeTable[index];
        }

        private static byte[] BuildEncodeTable()
        {
            var table = new byte[EncodeTableSize + 1];
            for (int i = 0; i <= EncodeTableSize; i++)
            {
                double linear = (double)i / EncodeTableSize;
                double v = linear <= 0.0031308
                    ? 12.92 * linear
                    : 1.055 * Math.Pow(linear, 1.0 / 2.4) - 0.055;
                int b = (int)Math.Round(v * 255.0);
                if (b < 0) b = 0;
                else if (b > 255) b = 255;
                table[i] = (byte)b;
            }
            return table;
        }

        private static double[] Multiply(double[] a, double[] b)
        {
            var result = new double[9];
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    result[row * 3 + col] =
                        a[row * 3] * b[col] +
                        a[row * 3 + 1] * b[3 + col] +
                        a[row * 3 + 2] * b[6 + col];
                }
            }
            return result;
        }

        private static bool TryInvert(double[] m, out double[] inv)
        {
            inv = null;
            double a = m[0], b = m[1], c = m[2];
            double d = m[3], e = m[4], f = m[5];
            double g = m[6], h = m[7], i = m[8];
            double A = e * i - f * h;
            double B = -(d * i - f * g);
            double C = d * h - e * g;
            double det = a * A + b * B + c * C;
            if (double.IsNaN(det) || Math.Abs(det) < 1e-12)
                return false;
            double invDet = 1.0 / det;
            inv = new[]
            {
                A * invDet, (c * h - b * i) * invDet, (b * f - c * e) * invDet,
                B * invDet, (a * i - c * g) * invDet, (c * d - a * f) * invDet,
                C * invDet, (b * g - a * h) * invDet, (a * e - b * d) * invDet,
            };
            return true;
        }
    }
}
