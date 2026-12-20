using System;
using System.Globalization;
using PhotoExifPreview.Core;

namespace QuickLook.Plugin.PhotoExifPreview
{
    /// <summary>
    /// UI language selection for the plugin: QuickLook runs with the Windows display language as
    /// CurrentUICulture, so Chinese cultures get Chinese and everything else falls back to English.
    /// </summary>
    internal static class UiText
    {
        public static UiLanguage DetectLanguage()
        {
            try
            {
                var culture = CultureInfo.CurrentUICulture;
                if (culture != null && string.Equals(culture.TwoLetterISOLanguageName, "zh", StringComparison.OrdinalIgnoreCase))
                    return UiLanguage.Chinese;
            }
            catch
            {
                // Fall through to English.
            }
            return UiLanguage.English;
        }

        public static string Pick(UiLanguage language, string zh, string en)
        {
            return Localized.Pick(language, zh, en);
        }
    }
}
