using System;
using System.IO;
using System.Runtime.InteropServices;
using L = PhotoExifPreview.Core.Localized;

namespace PhotoExifPreview.Core
{
    public sealed class DecodedImage
    {
        public int Width { get; set; }
        public int Height { get; set; }
        /// <summary>RGB24, top-down.</summary>
        public byte[] RgbPixels { get; set; }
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
                        _error = L.Pick(language, "libheif 仅在 Windows 上可用", "libheif is only available on Windows");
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
                        _error = L.Pick(language, "未找到 libheif 运行库（libheif/libheif.dll）", "libheif runtime not found (libheif/libheif.dll)");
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
                            _error = L.Pick(language,
                                "无法加载 libheif 依赖 " + dependency + "（Win32 错误 " + Marshal.GetLastWin32Error() + "）",
                                "Failed to load libheif dependency " + dependency + " (Win32 error " + Marshal.GetLastWin32Error() + ")");
                            error = _error;
                            return false;
                        }
                    }

                    if (LoadLibraryW(dllPath) == IntPtr.Zero)
                    {
                        _error = L.Pick(language,
                            "无法加载 libheif 运行库（Win32 错误 " + Marshal.GetLastWin32Error() + "；可能需要 x64 版 QuickLook 与 VC++ 2015–2022 x64 运行库）",
                            "Failed to load the libheif runtime (Win32 error " + Marshal.GetLastWin32Error() + "; an x64 QuickLook and the VC++ 2015–2022 x64 runtime may be required)");
                        error = _error;
                        return false;
                    }

                    _state = 1;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    _error = L.Pick(language, "libheif 初始化失败：", "libheif initialization failed: ") + ex.Message;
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
                    error = L.Pick(language, "文件为空", "The file is empty");
                    return null;
                }

                IntPtr ctx = heif_context_alloc();
                if (ctx == IntPtr.Zero)
                {
                    error = L.Pick(language, "libheif 初始化上下文失败", "libheif failed to allocate a context");
                    return null;
                }

                try
                {
                    var readError = heif_context_read_from_memory(ctx, data, (UIntPtr)(uint)data.Length, IntPtr.Zero);
                    if (!Check(readError, L.Pick(language, "读取 HEIF 容器失败", "Failed to read the HEIF container"), out error))
                        return null;

                    IntPtr handle;
                    var handleError = heif_context_get_primary_image_handle(ctx, out handle);
                    if (!Check(handleError, L.Pick(language, "获取主图像失败", "Failed to get the primary image"), out error))
                        return null;

                    try
                    {
                        IntPtr image;
                        var decodeError = heif_decode_image(handle, out image, ColorspaceRgb, ChromaInterleavedRgb, IntPtr.Zero);
                        if (!Check(decodeError, L.Pick(language, "解码 HEIF 像素失败", "Failed to decode the HEIF pixels"), out error))
                            return null;

                        try
                        {
                            int width = heif_image_get_width(image, ChannelInterleaved);
                            int height = heif_image_get_height(image, ChannelInterleaved);
                            if (width <= 0 || height <= 0 || (long)width * height > 200L * 1000 * 1000)
                            {
                                error = L.Pick(language, "HEIF 图像尺寸无效或过大", "Invalid or oversized HEIF image dimensions");
                                return null;
                            }

                            int stride;
                            IntPtr plane = heif_image_get_plane_readonly(image, ChannelInterleaved, out stride);
                            if (plane == IntPtr.Zero)
                            {
                                error = L.Pick(language, "libheif 返回空像素平面", "libheif returned an empty pixel plane");
                                return null;
                            }

                            var rgb = new byte[width * height * 3];
                            int rowBytes = width * 3;
                            for (int y = 0; y < height; y++)
                            {
                                Marshal.Copy(plane + y * stride, rgb, y * rowBytes, rowBytes);
                            }

                            return new DecodedImage { Width = width, Height = height, RgbPixels = rgb };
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
                    error = L.Pick(language, "libheif 运行库不可用（仅支持 Windows x64）：", "libheif runtime unavailable (Windows x64 only): ") + ex.Message;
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
