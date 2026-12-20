using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using L = PhotoExifPreview.Core.Localized;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Parsed HEVC preview payload of a Canon CR3 file (HDR PQ mode, e.g. EOS R5 Mark II):
    /// NAL units from the hvcC configuration box and the IMGD picture box, plus color info.
    /// Follows lumen-raw's previews.py (canon_hevc / _annex_b).
    /// </summary>
    public sealed class Cr3HevcPayload
    {
        public List<byte[]> Nals { get; set; } = new List<byte[]>();
        public int Width { get; set; }
        public int Height { get; set; }
        public bool HasColorInfo { get; set; }
        public int Primaries { get; set; } = 1;
        public int Transfer { get; set; } = 1;
        public int Matrix { get; set; } = 1;
        public bool FullRange { get; set; }
    }

    public sealed class Cr3HevcResult
    {
        /// <summary>RGB24, top-down, sensor orientation (the UI applies the RAW orientation).</summary>
        public byte[] RgbPixels { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        /// <summary>True when the stream signalled PQ (SMPTE ST 2084) and was tonemapped to SDR.</summary>
        public bool HdrPq { get; set; }
        public bool UsedWorkerThreads { get; set; }
    }

    public static class Cr3HevcParser
    {
        private const int HeadBytes = 4 * 1024 * 1024; // previews precede the sensor data (mdat)
        private const int MaxNals = 1024;
        private const int MaxNalLength = 64 * 1024 * 1024;

        private static readonly byte[] PreviewBoxes = { (byte)'P', (byte)'R', (byte)'V', (byte)'W', (byte)'T', (byte)'H', (byte)'M', (byte)'B' };

        /// <summary>Finds the first PRVW / THMB box carrying an HEVC (hvcC) payload in a .cr3 file.</summary>
        public static Cr3HevcPayload TryFind(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;

                var head = new byte[HeadBytes];
                int read;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    read = 0;
                    while (read < head.Length)
                    {
                        int n = stream.Read(head, read, head.Length - read);
                        if (n <= 0)
                            break;
                        read += n;
                    }
                }
                return Parse(head, read);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Testable entry point: parses the HEVC preview payload out of the first bytes of a CR3.</summary>
        public static Cr3HevcPayload Parse(byte[] head, int length)
        {
            if (head == null || length < 32)
                return null;

            for (int kindIndex = 0; kindIndex < 2; kindIndex++)
            {
                var kind = kindIndex == 0
                    ? new byte[] { (byte)'P', (byte)'R', (byte)'V', (byte)'W' }
                    : new byte[] { (byte)'T', (byte)'H', (byte)'M', (byte)'B' };

                int start = IndexOf(head, length, kind, 0);
                if (start < 4 || start + 20 > length)
                    continue;

                // [size u32][type 4][version u32][u16][width u16][height u16][u16][length u32][payload]
                int width = (head[start + 10] << 8) | head[start + 11];
                int height = (head[start + 12] << 8) | head[start + 13];
                long payloadLength = ((long)head[start + 16] << 24) | ((long)head[start + 17] << 16) |
                                     ((long)head[start + 18] << 8) | head[start + 19];
                if (width <= 0 || height <= 0 || payloadLength <= 0 || payloadLength > MaxNalLength)
                    continue;
                if (start + 20 + payloadLength > length)
                    continue;

                var payloadBuffer = new byte[(int)payloadLength];
                Array.Copy(head, start + 20, payloadBuffer, 0, payloadBuffer.Length);

                // The payload is a sequence of ISO BMFF boxes; an HEVC preview starts with hvcC.
                if (!ContainsHvcC(payloadBuffer))
                    continue;

                var parsed = ParsePayload(payloadBuffer, width, height);
                if (parsed != null)
                    return parsed;
            }

            return null;
        }

        private static bool ContainsHvcC(byte[] payload)
        {
            int limit = Math.Min(payload.Length, 64);
            return IndexOf(payload, limit, new byte[] { (byte)'h', (byte)'v', (byte)'c', (byte)'C' }, 0) >= 0;
        }

        private static Cr3HevcPayload ParsePayload(byte[] payload, int width, int height)
        {
            byte[] config = null, picture = null, colour = null;
            int position = 0;
            while (position + 8 <= payload.Length)
            {
                long size = ReadU32(payload, position);
                if (size < 8 || position + size > payload.Length)
                    break;

                int contentStart = position + 8;
                int contentLength = (int)size - 8;
                if (Matches(payload, position + 4, "hvcC"))
                {
                    config = new byte[contentLength];
                    Array.Copy(payload, contentStart, config, 0, contentLength);
                }
                else if (Matches(payload, position + 4, "IMGD"))
                {
                    picture = new byte[contentLength];
                    Array.Copy(payload, contentStart, picture, 0, contentLength);
                }
                else if (Matches(payload, position + 4, "colr"))
                {
                    colour = new byte[contentLength];
                    Array.Copy(payload, contentStart, colour, 0, contentLength);
                }

                position += (int)size;
            }

            if (config == null || picture == null || config.Length < 23)
                return null;

            var result = new Cr3HevcPayload { Width = width, Height = height };

            // hvcC: HEVCDecoderConfigurationRecord — lengthSizeMinusOne in byte 21, numOfArrays in byte 22.
            int nalLengthSize = (config[21] & 3) + 1;
            int arrayCount = config[22];
            int offset = 23;
            for (int a = 0; a < arrayCount; a++)
            {
                if (offset + 3 > config.Length)
                    return null;
                int count = (config[offset + 1] << 8) | config[offset + 2];
                offset += 3;
                for (int i = 0; i < count; i++)
                {
                    if (offset + 2 > config.Length)
                        return null;
                    int nalLength = (config[offset] << 8) | config[offset + 1];
                    offset += 2;
                    if (nalLength <= 0 || offset + nalLength > config.Length)
                        return null;
                    AddNal(result.Nals, config, offset, nalLength);
                    offset += nalLength;
                }
            }

            // IMGD: optional 4-byte length prefix covering the rest, then length-prefixed NAL units.
            int pictureOffset = 0;
            if (picture.Length >= 4 && ReadU32(picture, 0) == (uint)(picture.Length - 4))
                pictureOffset = 4;

            while (pictureOffset + nalLengthSize <= picture.Length)
            {
                long nalLength = nalLengthSize == 1 ? picture[pictureOffset]
                    : nalLengthSize == 2 ? ReadU16(picture, pictureOffset)
                    : nalLengthSize == 3 ? ((long)picture[pictureOffset] << 16) | ((long)picture[pictureOffset + 1] << 8) | picture[pictureOffset + 2]
                    : ReadU32(picture, pictureOffset);
                pictureOffset += nalLengthSize;
                if (nalLength <= 0 || nalLength > int.MaxValue || pictureOffset + nalLength > picture.Length)
                    return null;
                AddNal(result.Nals, picture, pictureOffset, (int)nalLength);
                pictureOffset += (int)nalLength;
            }

            if (result.Nals.Count == 0)
                return null;

            // colr: 'nclx' + primaries u16 + transfer u16 + matrix u16 + full_range flag (bit 7 of byte 10).
            if (colour != null && colour.Length >= 11 &&
                (Matches(colour, 0, "nclx") || Matches(colour, 0, "nclc")))
            {
                result.HasColorInfo = true;
                result.Primaries = (colour[4] << 8) | colour[5];
                result.Transfer = (colour[6] << 8) | colour[7];
                result.Matrix = (colour[8] << 8) | colour[9];
                result.FullRange = (colour[10] & 0x80) != 0;
            }

            return result;
        }

        private static void AddNal(List<byte[]> nals, byte[] source, int offset, int length)
        {
            if (nals.Count >= MaxNals)
                return;
            var nal = new byte[length];
            Array.Copy(source, offset, nal, 0, length);
            nals.Add(nal);
        }

        private static int IndexOf(byte[] data, int length, byte[] pattern, int start)
        {
            int end = length - pattern.Length;
            for (int i = Math.Max(0, start); i <= end; i++)
            {
                bool match = true;
                for (int j = 0; j < pattern.Length; j++)
                {
                    if (data[i + j] != pattern[j])
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                    return i;
            }
            return -1;
        }

        private static bool Matches(byte[] data, int offset, string ascii)
        {
            if (offset < 0 || offset + ascii.Length > data.Length)
                return false;
            for (int i = 0; i < ascii.Length; i++)
                if (data[offset + i] != (byte)ascii[i])
                    return false;
            return true;
        }

        private static int ReadU16(byte[] data, int offset)
        {
            return (data[offset] << 8) | data[offset + 1];
        }

        private static uint ReadU32(byte[] data, int offset)
        {
            return ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];
        }
    }

    /// <summary>
    /// Y'CbCr → sRGB conversion for decoded HEVC preview frames. PQ (SMPTE ST 2084) streams are
    /// tonemapped to SDR following lumen-raw's decode_hevc: BT.2408 reference white (203 nits)
    /// becomes SDR white with a smooth highlight roll-off, then BT.2020 primaries → BT.709.
    /// Pure managed so it can be unit-tested on every OS.
    /// </summary>
    public static class HevcColorConverter
    {
        private const double ReferenceWhite = 203.0;

        private static readonly double[,] Bt2020ToBt709 =
        {
            { 1.6605, -0.5876, -0.0728 },
            { -0.1246, 1.1329, -0.0083 },
            { -0.0182, -0.1006, 1.1187 },
        };

        /// <summary>
        /// Converts planar Y'CbCr (Y, Cb, Cr; 8- or 10-bit samples stored little-endian in 16-bit
        /// words when bitsPerSample &gt; 8) into RGB24.
        /// </summary>
        public static byte[] ConvertToRgb24(
            byte[] yPlane, int yStride, int yBits, int yWidth, int yHeight,
            byte[] cbPlane, int cbStride, int cbBits, int cbWidth, int cbHeight,
            byte[] crPlane, int crStride, int crBits, int crWidth, int crHeight,
            int primaries, int transfer, int matrix, bool fullRange)
        {
            if (yWidth <= 0 || yHeight <= 0)
                throw new ArgumentException("Invalid image dimensions.");

            bool mono = cbPlane == null || crPlane == null;
            bool pq = transfer == 16;
            double kr, kb;
            if (matrix == 9) { kr = 0.2627; kb = 0.0593; }       // BT.2020
            else if (matrix == 5 || matrix == 6) { kr = 0.299; kb = 0.114; } // BT.601
            else { kr = 0.2126; kb = 0.0722; }                    // BT.709 / sRGB
            double kg = 1.0 - kr - kb;

            bool to709 = primaries == 9 && !pq;
            var rgb = new byte[yWidth * yHeight * 3];

            for (int y = 0; y < yHeight; y++)
            {
                int cy = mono || cbHeight <= 0 ? 0 : Math.Min(cbHeight - 1, (int)((long)y * cbHeight / yHeight));
                int crY = mono || crHeight <= 0 ? 0 : Math.Min(crHeight - 1, (int)((long)y * crHeight / yHeight));
                int outRow = y * yWidth * 3;

                for (int x = 0; x < yWidth; x++)
                {
                    double yn = NormalizeLuma(yPlane, yStride, x, y, yBits, fullRange);
                    double cb = 0, cr = 0;
                    if (!mono)
                    {
                        int cx = Math.Min(cbWidth - 1, (int)((long)x * cbWidth / yWidth));
                        int crX = Math.Min(crWidth - 1, (int)((long)x * crWidth / yWidth));
                        cb = NormalizeChroma(cbPlane, cbStride, cx, cy, cbBits, fullRange);
                        cr = NormalizeChroma(crPlane, crStride, crX, crY, crBits, fullRange);
                    }

                    // Y'CbCr → non-linear R'G'B' (Cb, Cr in −0.5 … +0.5).
                    double r = yn + 2.0 * (1.0 - kr) * cr;
                    double b = yn + 2.0 * (1.0 - kb) * cb;
                    double g = (yn - kr * r - kb * b) / kg;

                    int o = outRow + x * 3;
                    if (pq)
                    {
                        double lr = PqToLinear(r);
                        double lg = PqToLinear(g);
                        double lb = PqToLinear(b);
                        if (primaries == 9)
                        {
                            double nr = Bt2020ToBt709[0, 0] * lr + Bt2020ToBt709[0, 1] * lg + Bt2020ToBt709[0, 2] * lb;
                            double ng = Bt2020ToBt709[1, 0] * lr + Bt2020ToBt709[1, 1] * lg + Bt2020ToBt709[1, 2] * lb;
                            double nb = Bt2020ToBt709[2, 0] * lr + Bt2020ToBt709[2, 1] * lg + Bt2020ToBt709[2, 2] * lb;
                            lr = nr; lg = ng; lb = nb;
                        }
                        rgb[o] = ToByte(LinearToSrgb(SdrToneMap(Math.Max(lr, 0))));
                        rgb[o + 1] = ToByte(LinearToSrgb(SdrToneMap(Math.Max(lg, 0))));
                        rgb[o + 2] = ToByte(LinearToSrgb(SdrToneMap(Math.Max(lb, 0))));
                    }
                    else if (to709)
                    {
                        // SDR, BT.2020 primaries: linearise, convert primaries to BT.709, re-encode.
                        double lr = SrgbToLinear(r), lg = SrgbToLinear(g), lb = SrgbToLinear(b);
                        double nr = Bt2020ToBt709[0, 0] * lr + Bt2020ToBt709[0, 1] * lg + Bt2020ToBt709[0, 2] * lb;
                        double ng = Bt2020ToBt709[1, 0] * lr + Bt2020ToBt709[1, 1] * lg + Bt2020ToBt709[1, 2] * lb;
                        double nb = Bt2020ToBt709[2, 0] * lr + Bt2020ToBt709[2, 1] * lg + Bt2020ToBt709[2, 2] * lb;
                        rgb[o] = ToByte(LinearToSrgb(nr));
                        rgb[o + 1] = ToByte(LinearToSrgb(ng));
                        rgb[o + 2] = ToByte(LinearToSrgb(nb));
                    }
                    else
                    {
                        rgb[o] = ToByte(r);
                        rgb[o + 1] = ToByte(g);
                        rgb[o + 2] = ToByte(b);
                    }
                }
            }

            return rgb;
        }

        private static double NormalizeLuma(byte[] plane, int stride, int x, int y, int bits, bool fullRange)
        {
            int value = ReadSample(plane, stride, x, y, bits);
            if (fullRange)
            {
                int max = (1 << bits) - 1;
                return value / (double)max;
            }
            int scale = 1 << (bits - 8);
            return (value - 16 * scale) / (219.0 * scale);
        }

        private static double NormalizeChroma(byte[] plane, int stride, int x, int y, int bits, bool fullRange)
        {
            int value = ReadSample(plane, stride, x, y, bits);
            int half = 1 << (bits - 1);
            if (fullRange)
            {
                int max = (1 << bits) - 1;
                return (value - half) / (double)max;
            }
            int scale = 1 << (bits - 8);
            return (value - 128 * scale) / (224.0 * scale);
        }

        private static int ReadSample(byte[] plane, int stride, int x, int y, int bits)
        {
            if (bits > 8)
            {
                int offset = y * stride + x * 2;
                return plane[offset] | (plane[offset + 1] << 8);
            }
            return plane[y * stride + x];
        }

        /// <summary>SMPTE ST 2084 EOTF: normalized PQ signal → absolute luminance in nits.</summary>
        internal static double PqToLinear(double signal)
        {
            const double m1 = 2610.0 / 16384.0;
            const double m2 = 2523.0 / 4096.0 * 128.0;
            const double c1 = 3424.0 / 4096.0;
            const double c2 = 2413.0 / 4096.0 * 32.0;
            const double c3 = 2392.0 / 4096.0 * 32.0;

            if (signal <= 0)
                return 0;
            if (signal > 1)
                signal = 1;
            double power = Math.Pow(signal, 1.0 / m2);
            double numerator = power - c1;
            if (numerator <= 0)
                return 0;
            double value = numerator / (c2 - c3 * power);
            return 10000.0 * Math.Pow(value, 1.0 / m1);
        }

        /// <summary>BT.2408 reference white (203 nits) → SDR white, brighter highlights roll off smoothly.</summary>
        internal static double SdrToneMap(double nits)
        {
            double x = nits / ReferenceWhite;
            if (x <= 0.8)
                return x;
            return 0.8 + 0.2 * (1.0 - Math.Exp(-(x - 0.8) / 0.2));
        }

        private static double SrgbToLinear(double v)
        {
            if (v <= 0.04045)
                return v / 12.92;
            return Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        private static double LinearToSrgb(double v)
        {
            if (v <= 0.0031308)
                return 12.92 * v;
            return 1.055 * Math.Pow(v, 1.0 / 2.4) - 0.055;
        }

        private static byte ToByte(double v)
        {
            if (v <= 0) return 0;
            if (v >= 1) return 255;
            return (byte)Math.Round(v * 255.0);
        }
    }

    /// <summary>Loads libde265.dll (already shipped in libheif/ for HEIF decoding) and decodes HEVC.</summary>
    public static class De265Native
    {
        private const string Dll = "libde265.dll";
        private static readonly object Gate = new object();
        private static int _state; // 0 not tried, 1 ready, -1 unavailable
        private static string _error;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_init();

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr de265_new_decoder();

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_free_decoder(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_start_worker_threads(IntPtr ctx, int numberOfThreads);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_push_NAL(IntPtr ctx, byte[] data, int length, long pts, IntPtr userData);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_flush_data(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_decode(IntPtr ctx, out int more);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr de265_get_next_picture(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void de265_release_next_picture(IntPtr ctx);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_get_image_width(IntPtr image, int channel);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_get_image_height(IntPtr image, int channel);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_get_chroma_format(IntPtr image);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_get_bits_per_pixel(IntPtr image, int channel);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr de265_get_image_plane(IntPtr image, int channel, out int outStride);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_get_image_full_range_flag(IntPtr image);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_get_image_colour_primaries(IntPtr image);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_get_image_transfer_characteristics(IntPtr image);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int de265_get_image_matrix_coefficients(IntPtr image);

        public static bool EnsureLoaded(UiLanguage language, out string error)
        {
            lock (Gate)
            {
                if (_state == 1) { error = null; return true; }
                if (_state == -1) { error = _error; return false; }

                _state = -1;
                try
                {
                    if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                    {
                        _error = L.Pick(language, "libde265 仅在 Windows 上可用", "libde265 is only available on Windows");
                        error = _error;
                        return false;
                    }

                    string baseDir = Path.GetDirectoryName(typeof(De265Native).Assembly.Location) ?? ".";
                    string dir = Environment.GetEnvironmentVariable("PHOTOEXIF_LIBHEIF_DIR");
                    if (string.IsNullOrEmpty(dir))
                        dir = Path.Combine(baseDir, "libheif");
                    string dllPath = Path.Combine(dir, "libde265.dll");
                    if (!File.Exists(dllPath))
                    {
                        _error = L.Pick(language, "未找到 libde265 运行库（libheif/libde265.dll）", "libde265 runtime not found (libheif/libde265.dll)");
                        error = _error;
                        return false;
                    }

                    if (LoadLibraryW(dllPath) == IntPtr.Zero)
                    {
                        _error = L.Pick(language,
                            "无法加载 libde265 运行库（Win32 错误 " + Marshal.GetLastWin32Error() + "；可能需要 x64 版 QuickLook 与 VC++ 2015–2022 x64 运行库）",
                            "Failed to load the libde265 runtime (Win32 error " + Marshal.GetLastWin32Error() + "; an x64 QuickLook and the VC++ 2015–2022 x64 runtime may be required)");
                        error = _error;
                        return false;
                    }

                    _state = 1;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    _error = L.Pick(language, "libde265 初始化失败：", "libde265 initialization failed: ") + ex.Message;
                    error = _error;
                    return false;
                }
            }
        }
    }

    public static class Cr3HevcPreview
    {
        /// <summary>
        /// Decodes the HEVC preview embedded in a Canon CR3 file. Returns null when the file has no
        /// HEVC preview (e.g. CR3 files with a JPEG preview are handled by the LibRaw layer) or
        /// when decoding is unavailable; <paramref name="error"/> then explains why.
        /// </summary>
        public static Cr3HevcResult TryDecode(string path, UiLanguage language, out string error)
        {
            error = null;
            var payload = Cr3HevcParser.TryFind(path);
            if (payload == null)
                return null;

            if (!De265Native.EnsureLoaded(language, out error))
                return null;

            // libde265 worker threads: HEVC decode is the heaviest step of a CR3 preview, so let it
            // use a few cores, but leave the rest of the machine alone (the preview stays a light task).
            int workers = Math.Min(Math.Max(Environment.ProcessorCount - 1, 1), 4);

            Cr3HevcResult result;
            // Multi-threaded worker-thread decoding can be picky about flush timing; fall back to the
            // single-threaded decoder if it did not produce a picture.
            if (workers > 1 && TryDecodeOnce(payload, workers, language, out result, out error))
                return result;
            if (TryDecodeOnce(payload, 0, language, out result, out error))
                return result;
            return null;
        }

        private static bool TryDecodeOnce(Cr3HevcPayload payload, int workerThreads, UiLanguage language,
            out Cr3HevcResult result, out string error)
        {
            result = null;
            error = null;
            IntPtr ctx = IntPtr.Zero;
            IntPtr picture = IntPtr.Zero;
            try
            {
                De265Native.de265_init();
                ctx = De265Native.de265_new_decoder();
                if (ctx == IntPtr.Zero)
                {
                    error = L.Pick(language, "libde265 创建解码器失败", "libde265 failed to create a decoder");
                    return false;
                }

                if (workerThreads > 1)
                    De265Native.de265_start_worker_threads(ctx, workerThreads);

                foreach (var nal in payload.Nals)
                {
                    if (De265Native.de265_push_NAL(ctx, nal, nal.Length, 0, IntPtr.Zero) != 0)
                    {
                        error = L.Pick(language, "libde265 推送 NAL 失败", "libde265 failed to push a NAL unit");
                        return false;
                    }
                }
                De265Native.de265_flush_data(ctx);

                int more = 1;
                for (int iteration = 0; iteration < 500 && more != 0; iteration++)
                {
                    De265Native.de265_decode(ctx, out more);
                    IntPtr img = De265Native.de265_get_next_picture(ctx);
                    if (img != IntPtr.Zero)
                    {
                        picture = img;
                        break;
                    }
                }

                if (picture == IntPtr.Zero)
                {
                    error = L.Pick(language, "libde265 未解码出图像", "libde265 did not produce a picture");
                    return false;
                }

                int width = De265Native.de265_get_image_width(picture, 0);
                int height = De265Native.de265_get_image_height(picture, 0);
                if (width <= 0 || height <= 0 || (long)width * height > 200L * 1000 * 1000)
                {
                    error = L.Pick(language, "HEVC 图像尺寸无效或过大", "Invalid or oversized HEVC image dimensions");
                    return false;
                }

                int chromaFormat = De265Native.de265_get_chroma_format(picture); // 0 mono, 1 4:2:0, 2 4:2:2, 3 4:4:4
                int yBits = De265Native.de265_get_bits_per_pixel(picture, 0);
                int cbBits = De265Native.de265_get_bits_per_pixel(picture, 1);
                int crBits = De265Native.de265_get_bits_per_pixel(picture, 2);

                int yStride, cbStride = 0, crStride = 0;
                IntPtr yPtr = De265Native.de265_get_image_plane(picture, 0, out yStride);
                int cbWidth = 0, cbHeight = 0, crWidth = 0, crHeight = 0;
                byte[] yPlane = CopyPlane(yPtr, yStride, width, height, yBits);

                byte[] cbPlane = null, crPlane = null;
                if (chromaFormat != 0)
                {
                    IntPtr cbPtr = De265Native.de265_get_image_plane(picture, 1, out cbStride);
                    IntPtr crPtr = De265Native.de265_get_image_plane(picture, 2, out crStride);
                    cbWidth = De265Native.de265_get_image_width(picture, 1);
                    cbHeight = De265Native.de265_get_image_height(picture, 1);
                    crWidth = De265Native.de265_get_image_width(picture, 2);
                    crHeight = De265Native.de265_get_image_height(picture, 2);
                    cbPlane = CopyPlane(cbPtr, cbStride, cbWidth, cbHeight, cbBits);
                    crPlane = CopyPlane(crPtr, crStride, crWidth, crHeight, crBits);
                }

                // Color signalling: the CR3 colr box (nclx) wins, matching lumen-raw; fall back to the
                // stream's VUI values reported by libde265.
                int primaries = payload.HasColorInfo ? payload.Primaries : De265Native.de265_get_image_colour_primaries(picture);
                int transfer = payload.HasColorInfo ? payload.Transfer : De265Native.de265_get_image_transfer_characteristics(picture);
                int matrix = payload.HasColorInfo ? payload.Matrix : De265Native.de265_get_image_matrix_coefficients(picture);
                bool fullRange = payload.HasColorInfo ? payload.FullRange : De265Native.de265_get_image_full_range_flag(picture) != 0;
                if (primaries == 0) primaries = 1;
                if (transfer == 0) transfer = 1;
                if (matrix == 0) matrix = 1;

                if (yPtr == IntPtr.Zero || (chromaFormat != 0 && (cbPlane == null || crPlane == null)))
                {
                    error = L.Pick(language, "libde265 返回空像素平面", "libde265 returned an empty pixel plane");
                    return false;
                }

                byte[] rgb = HevcColorConverter.ConvertToRgb24(
                    yPlane, yStride, yBits, width, height,
                    cbPlane, cbStride, cbBits, cbWidth, cbHeight,
                    crPlane, crStride, crBits, crWidth, crHeight,
                    primaries, transfer, matrix, fullRange);

                result = new Cr3HevcResult
                {
                    RgbPixels = rgb,
                    Width = width,
                    Height = height,
                    HdrPq = transfer == 16,
                    UsedWorkerThreads = workerThreads > 1,
                };
                return true;
            }
            catch (Exception ex)
            {
                if (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
                    error = L.Pick(language, "libde265 运行库不可用（仅支持 Windows x64）：", "libde265 runtime unavailable (Windows x64 only): ") + ex.Message;
                else
                    error = ex.Message;
                return false;
            }
            finally
            {
                try
                {
                    if (ctx != IntPtr.Zero)
                    {
                        if (picture != IntPtr.Zero)
                            De265Native.de265_release_next_picture(ctx);
                        De265Native.de265_free_decoder(ctx);
                    }
                }
                catch
                {
                    // ignored
                }
            }
        }

        private static byte[] CopyPlane(IntPtr pointer, int stride, int planeWidth, int planeHeight, int bits)
        {
            if (pointer == IntPtr.Zero || planeWidth <= 0 || planeHeight <= 0)
                return null;
            int rowBytes = planeWidth * (bits > 8 ? 2 : 1);
            if (stride < rowBytes)
                return null;
            var plane = new byte[(long)stride * planeHeight];
            Marshal.Copy(pointer, plane, 0, plane.Length);
            return plane;
        }
    }
}
