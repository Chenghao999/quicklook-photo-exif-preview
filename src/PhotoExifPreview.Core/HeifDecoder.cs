using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace PhotoExifPreview.Core
{
    public sealed class DecodedImage
    {
        public int Width { get; set; }
        public int Height { get; set; }
        /// <summary>RGB24, top-down.</summary>
        public byte[] RgbPixels { get; set; }

        /// <summary>HDR handling note (e.g. "HDR PQ → SDR", "HDR gain map 5.3× · SDR"), null for SDR.</summary>
        public string HdrInfo { get; set; }
    }

    /// <summary>
    /// Minimal libheif bindings used to decode HEIC/HEIF/AVIF photos on Windows without relying on
    /// the Microsoft Store HEIF/HEVC extensions. libheif.dll (self-contained, with libde265 and
    /// dav1d/libaom) is loaded from the plugin's libheif folder.
    /// </summary>
    public static class HeifDecoder
    {
        private const string Dll = "libheif.dll";
        private const int ColorspaceRgb = 1;
        private const int ChromaInterleavedRgb = 10;
        private const int ChannelInterleaved = 10;

        private static readonly object Gate = new object();
        private static int _state;
        private static string _error;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        [StructLayout(LayoutKind.Sequential)]
        private struct HeifError
        {
            public int Code;
            public int Subcode;
            public IntPtr Message;
        }

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr heif_context_alloc();

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern void heif_context_free(IntPtr ctx);

        // "read_from_memory" copies the data into the context, so the managed buffer does not have
        // to outlive the call.
        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, EntryPoint = "heif_context_read_from_memory")]
        private static extern HeifError heif_context_read_from_memory(
            IntPtr ctx, byte[] memory, UIntPtr size, IntPtr options);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern HeifError heif_context_get_primary_image_handle(IntPtr ctx, out IntPtr handle);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern void heif_image_handle_release(IntPtr handle);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern HeifError heif_decode_image(
            IntPtr handle, out IntPtr image, int colorspace, int chroma, IntPtr options);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern int heif_image_get_width(IntPtr image, int channel);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern int heif_image_get_height(IntPtr image, int channel);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr heif_image_get_plane_readonly(IntPtr image, int channel, out int outStride);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern void heif_image_release(IntPtr image);

        [StructLayout(LayoutKind.Sequential)]
        private struct NclxProfile
        {
            public byte version;
            public int color_primaries;
            public int transfer_characteristics;
            public int matrix_coefficients;
            public byte full_range_flag;
        }

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern HeifError heif_image_handle_get_nclx_color_profile(IntPtr handle, out IntPtr profile);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        private static extern void heif_nclx_color_profile_free(IntPtr profile);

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
                        _error = language.Get(LocKeys.T0070);
                        error = _error;
                        return false;
                    }

                    string baseDir = Path.GetDirectoryName(typeof(HeifDecoder).Assembly.Location) ?? ".";
                    string heifDir = Environment.GetEnvironmentVariable("PHOTOEXIF_LIBHEIF_DIR");
                    if (string.IsNullOrEmpty(heifDir))
                        heifDir = Path.Combine(baseDir, "libheif");
                    string dllPath = Path.Combine(heifDir, "libheif.dll");
                    if (!File.Exists(dllPath))
                    {
                        _error = language.Get(LocKeys.T0071);
                        error = _error;
                        return false;
                    }

                    // libheif imports its codec libraries at load time; preload them from the
                    // same folder with absolute paths first.
                    foreach (var dependency in new[] { "libde265.dll", "dav1d.dll" })
                    {
                        string dependencyPath = Path.Combine(heifDir, dependency);
                        if (File.Exists(dependencyPath) && LoadLibraryW(dependencyPath) == IntPtr.Zero)
                        {
                            _error = string.Format(language.Get(LocKeys.T0238), dependency, Marshal.GetLastWin32Error());
                            error = _error;
                            return false;
                        }
                    }

                    if (LoadLibraryW(dllPath) == IntPtr.Zero)
                    {
                        _error = string.Format(language.Get(LocKeys.T0239), Marshal.GetLastWin32Error());
                        error = _error;
                        return false;
                    }

                    _state = 1;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    _error = language.Get(LocKeys.T0072) + ex.Message;
                    error = _error;
                    return false;
                }
            }
        }

        public static DecodedImage Decode(string path, UiLanguage language, out string error)
        {
            error = null;
            if (!EnsureLoaded(language, out error))
                return null;

            try
            {
                var data = File.ReadAllBytes(path);
                if (data.Length == 0)
                {
                    error = language.Get(LocKeys.T0073);
                    return null;
                }

                IntPtr ctx = heif_context_alloc();
                if (ctx == IntPtr.Zero)
                {
                    error = language.Get(LocKeys.T0074);
                    return null;
                }

                try
                {
                    var readError = heif_context_read_from_memory(ctx, data, (UIntPtr)(uint)data.Length, IntPtr.Zero);
                    if (!Check(readError, language.Get(LocKeys.T0075), out error))
                        return null;

                    IntPtr handle;
                    var handleError = heif_context_get_primary_image_handle(ctx, out handle);
                    if (!Check(handleError, language.Get(LocKeys.T0076), out error))
                        return null;

                    try
                    {
                        IntPtr image;
                        var decodeError = heif_decode_image(handle, out image, ColorspaceRgb, ChromaInterleavedRgb, IntPtr.Zero);
                        if (!Check(decodeError, language.Get(LocKeys.T0077), out error))
                            return null;

                        try
                        {
                            int width = heif_image_get_width(image, ChannelInterleaved);
                            int height = heif_image_get_height(image, ChannelInterleaved);
                            if (width <= 0 || height <= 0 || (long)width * height > 200L * 1000 * 1000)
                            {
                                error = language.Get(LocKeys.T0078);
                                return null;
                            }

                            int stride;
                            IntPtr plane = heif_image_get_plane_readonly(image, ChannelInterleaved, out stride);
                            if (plane == IntPtr.Zero)
                            {
                                error = language.Get(LocKeys.T0079);
                                return null;
                            }

                            var rgb = new byte[width * height * 3];
                            int rowBytes = width * 3;
                            for (int y = 0; y < height; y++)
                            {
                                Marshal.Copy(plane + y * stride, rgb, y * rowBytes, rowBytes);
                            }

                            // HDR handling: a PQ/HLG primary image is tone-mapped to SDR; Apple HDR
                            // gain map files keep their SDR base image (the correct SDR rendition)
                            // and report the gain map metadata.
                            string hdrInfo = null;
                            try
                            {
                                IntPtr nclxPtr;
                                if (heif_image_handle_get_nclx_color_profile(handle, out nclxPtr).Code == 0 &&
                                    nclxPtr != IntPtr.Zero)
                                {
                                    try
                                    {
                                        var nclx = (NclxProfile)Marshal.PtrToStructure(nclxPtr, typeof(NclxProfile));
                                        if (HdrHeic.IsHdrTransfer(nclx.transfer_characteristics))
                                        {
                                            rgb = HdrHeic.ConvertToSdr(rgb, width, height, nclx.transfer_characteristics);
                                            hdrInfo = nclx.transfer_characteristics == HdrHeic.TransferPq
                                                ? "HDR PQ → SDR"
                                                : "HDR HLG → SDR";
                                        }
                                    }
                                    finally
                                    {
                                        heif_nclx_color_profile_free(nclxPtr);
                                    }
                                }
                            }
                            catch
                            {
                                // nclx lookup is best-effort.
                            }
                            if (hdrInfo == null)
                            {
                                double headroom;
                                int gainVersion;
                                if (HdrHeic.TryParseAppleGainMap(data, out headroom, out gainVersion))
                                    hdrInfo = string.Format(CultureInfo.InvariantCulture, "HDR gain map {0:0.#}× · SDR", headroom);
                                else if (HdrHeic.HasAppleGainMapAuxType(data))
                                    hdrInfo = "HDR gain map · SDR";
                            }

                            return new DecodedImage { Width = width, Height = height, RgbPixels = rgb, HdrInfo = hdrInfo };
                        }
                        finally
                        {
                            heif_image_release(image);
                        }
                    }
                    finally
                    {
                        heif_image_handle_release(handle);
                    }
                }
                finally
                {
                    heif_context_free(ctx);
                }
            }
            catch (Exception ex)
            {
                if (ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException)
                    error = language.Get(LocKeys.T0080) + ex.Message;
                else
                    error = ex.Message;
                return null;
            }
        }

        private static bool Check(HeifError err, string what, out string error)
        {
            if (err.Code == 0)
            {
                error = null;
                return true;
            }

            string message = err.Message != IntPtr.Zero ? Marshal.PtrToStringAnsi(err.Message) : null;
            error = what + "（" + err.Code + (string.IsNullOrEmpty(message) ? string.Empty : "：" + message) + "）";
            return false;
        }
    }
}
