using System;
using System.Globalization;
using System.Runtime.InteropServices;
using PhotoExifPreview.Core;

namespace QuickLook.Plugin.PhotoExifPreview
{
    /// <summary>
    /// UI language selection for the plugin: Simplified Chinese (zh-CN / zh-SG / zh-Hans*),
    /// Traditional Chinese (zh-TW / zh-HK / zh-MO / zh-Hant*) or English, following the Windows
    /// display language.
    ///
    /// QuickLook itself translates with CultureInfo.CurrentUICulture, but the plugin has been seen
    /// running with an English CurrentUICulture on a Chinese Windows + Chinese QuickLook, so the
    /// detector also consults InstalledUICulture and Win32 GetUserDefaultUILanguage() (see
    /// UiLanguageDetector for the exact order).
    /// </summary>
    internal static class UiText
    {
        public static UiLanguage DetectLanguage()
        {
            string currentUiCulture = null;
            string installedUiCulture = null;
            int? userDefaultUiLanguage = null;

            try
            {
                currentUiCulture = CultureInfo.CurrentUICulture != null ? CultureInfo.CurrentUICulture.Name : null;
            }
            catch
            {
                // Ignore and try the next signal.
            }

            try
            {
                installedUiCulture = CultureInfo.InstalledUICulture != null ? CultureInfo.InstalledUICulture.Name : null;
            }
            catch
            {
                // Ignore and try the next signal.
            }

            try
            {
                userDefaultUiLanguage = GetUserDefaultUILanguage();
            }
            catch
            {
                // Not Windows, or the export is unavailable: rely on the culture names only.
            }

            return UiLanguageDetector.Detect(currentUiCulture, installedUiCulture, userDefaultUiLanguage);
        }

        public static string Pick(UiLanguage language, string zh, string en)
        {
            return Localized.Pick(language, zh, en);
        }

        [DllImport("kernel32.dll")]
        private static extern ushort GetUserDefaultUILanguage();
    }
}
