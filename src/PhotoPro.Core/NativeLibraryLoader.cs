using System;
using System.IO;
using System.Runtime.InteropServices;

namespace PhotoPro.Core
{
    public enum NativeArchitecture { X64, X86, Arm64, Other }

    /// <summary>
    /// Shared native DLL loading for the RAW / HEIF / HEVC decoders: Windows-only check, dependency
    /// preloading with absolute paths, state caching and localised error messages.
    ///
    /// Architecture layout: native DLLs ship in per-architecture subfolders
    /// (&lt;folder&gt;/x64/…, &lt;folder&gt;/x86/…, &lt;folder&gt;/arm64/…), matching the architectures the
    /// QuickLook host builds for (AnyCPU;x64;ARM64, plus x86). The loader looks in the subfolder for
    /// the current process architecture first; flat DLLs in the runtime folder are only used on x64
    /// for backward compatibility, other architectures never fall back to them.
    /// </summary>
    public static class NativeLibraryLoader
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpFileName);

        public static bool IsWindows
        {
            get { return Environment.OSVersion.Platform == PlatformID.Win32NT; }
        }

        public static NativeArchitecture ProcessArchitecture
        {
            get
            {
                switch (RuntimeInformation.ProcessArchitecture)
                {
                    case Architecture.X64: return NativeArchitecture.X64;
                    case Architecture.X86: return NativeArchitecture.X86;
                    case Architecture.Arm64: return NativeArchitecture.Arm64;
                    default: return NativeArchitecture.Other;
                }
            }
        }

        public static string ArchitectureFolder
        {
            get
            {
                switch (ProcessArchitecture)
                {
                    case NativeArchitecture.X64: return "x64";
                    case NativeArchitecture.X86: return "x86";
                    case NativeArchitecture.Arm64: return "arm64";
                    default: return "other";
                }
            }
        }

        /// <summary>Resolves a DLL inside a runtime folder, preferring the architecture subfolder.</summary>
        public static string ResolveDllPath(string directory, string dllName)
        {
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(dllName))
                return null;
            string archPath = Path.Combine(Path.Combine(directory, ArchitectureFolder), dllName);
            if (File.Exists(archPath))
                return archPath;
            // Only the x64 runtime ships flat DLLs; other architectures require their own subfolder.
            if (ProcessArchitecture == NativeArchitecture.X64)
            {
                string flat = Path.Combine(directory, dllName);
                if (File.Exists(flat))
                    return flat;
            }
            return null;
        }

        public static bool EnsureLoaded(object gate, ref int state, ref string cachedError, Type anchor,
            string envVar, string subFolder, string dllName, string[] dependencies,
            string notWindowsKey, string missingKey, string dependencyFailKey, string loadFailKey, string initFailKey,
            UiLanguage language, out string error)
        {
            lock (gate)
            {
                if (state == 1)
                {
                    error = null;
                    return true;
                }
                if (state == -1)
                {
                    error = cachedError;
                    return false;
                }

                state = -1;
                try
                {
                    if (!IsWindows)
                    {
                        cachedError = language.Get(notWindowsKey);
                        error = cachedError;
                        return false;
                    }

                    string baseDir = Path.GetDirectoryName(anchor.Assembly.Location) ?? ".";
                    string directory = Environment.GetEnvironmentVariable(envVar);
                    // Backward compatibility: versions before the PhotoExifPreview -> Photo Pro rename
                    // read PHOTOEXIF_* variables; keep honouring them when the new name is unset.
                    if (string.IsNullOrEmpty(directory) && envVar != null && envVar.StartsWith("PHOTOPRO_", StringComparison.Ordinal))
                        directory = Environment.GetEnvironmentVariable("PHOTOEXIF_" + envVar.Substring("PHOTOPRO_".Length));
                    if (string.IsNullOrEmpty(directory))
                        directory = Path.Combine(baseDir, subFolder);

                    string dllPath = ResolveDllPath(directory, dllName);
                    if (dllPath == null)
                    {
                        cachedError = language.Get(missingKey);
                        error = cachedError;
                        return false;
                    }

                    string usedDir = Path.GetDirectoryName(dllPath);
                    if (dependencies != null)
                    {
                        foreach (var dependency in dependencies)
                        {
                            string dependencyPath = Path.Combine(usedDir, dependency);
                            if (File.Exists(dependencyPath) && LoadLibraryW(dependencyPath) == IntPtr.Zero)
                            {
                                cachedError = string.Format(language.Get(dependencyFailKey), dependency, Marshal.GetLastWin32Error());
                                error = cachedError;
                                return false;
                            }
                        }
                    }

                    if (LoadLibraryW(dllPath) == IntPtr.Zero)
                    {
                        cachedError = string.Format(language.Get(loadFailKey), Marshal.GetLastWin32Error());
                        error = cachedError;
                        return false;
                    }

                    state = 1;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    cachedError = language.Get(initFailKey) + ex.Message;
                    error = cachedError;
                    return false;
                }
            }
        }
    }
}
