using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using PhotoExifPreview.Core;
using QuickLook.Common.Helpers;

namespace QuickLook.Plugin.PhotoExifPreview
{
    /// <summary>
    /// UI language selection and translation for the plugin. Translations live in the plugin's own
    /// Translations.config (shipped next to the plugin DLL, same XML layout as QuickLook's), read
    /// through QuickLook.Common's TranslationHelper with an explicit path. Fallback order is the
    /// same as QuickLook's: exact locale → parent language → en → the key itself.
    ///
    /// QuickLook itself translates with CultureInfo.CurrentUICulture, but the plugin has been seen
    /// running with an English CurrentUICulture on a Chinese Windows + Chinese QuickLook, so the
    /// detector also consults InstalledUICulture and Win32 GetUserDefaultUILanguage() (see
    /// UiLanguageDetector for the exact order).
    /// </summary>
    internal static class UiText
    {
        public static string ConfigPath
        {
            get
            {
                string dir = Path.GetDirectoryName(typeof(UiText).Assembly.Location) ?? ".";
                return Path.Combine(dir, "Translations.config");
            }
        }

        public static UiLanguage DetectLanguage()
        {
            CultureInfo current = null;
            CultureInfo installed = null;
            int? userDefaultUiLanguage = null;

            try
            {
                current = CultureInfo.CurrentUICulture;
            }
            catch
            {
                // Ignore and try the next signal.
            }

            try
            {
                installed = CultureInfo.InstalledUICulture;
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

            UiLanguage detected = UiLanguageDetector.Detect(
                current != null ? current.Name : null,
                installed != null ? installed.Name : null,
                userDefaultUiLanguage);

            CultureInfo culture;
            if (detected.IsSimplifiedChinese)
                culture = new CultureInfo("zh-CN");
            else if (detected.IsTraditionalChinese)
                culture = new CultureInfo("zh-TW");
            else if (current != null && !string.IsNullOrEmpty(current.Name))
                culture = current;
            else if (installed != null && !string.IsNullOrEmpty(installed.Name))
                culture = installed;
            else
                culture = CultureInfo.GetCultureInfo("en");

            string file = ConfigPath;
            CultureInfo locale = culture;
            return UiLanguage.Create(culture.Name, id => TranslationHelper.Get(id, file, locale, id));
        }

        [DllImport("kernel32.dll")]
        private static extern ushort GetUserDefaultUILanguage();
    }
}
