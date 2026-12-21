using System;
using System.Globalization;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Chooses the plugin UI language from the host environment:
    /// Simplified Chinese (zh-CN / zh-SG / zh-Hans*), Traditional Chinese (zh-TW / zh-HK / zh-MO /
    /// zh-Hant* / zh-CHT) or English.
    ///
    /// Order of the signals (first Chinese signal wins, everything else falls back to English):
    ///   1. <c>CultureInfo.CurrentUICulture</c> — the thread / Windows display language QuickLook itself
    ///      translates with (<c>TranslationHelper</c> reads the same value).
    ///   2. <c>CultureInfo.InstalledUICulture</c> — the UI language Windows was installed with.
    ///   3. Win32 <c>GetUserDefaultUILanguage()</c> — the user's display language (LANGID); the primary
    ///      language id is the low 10 bits, 0x04 = Chinese (zh-CN, zh-TW, zh-HK, zh-SG, ...), and the
    ///      sublanguage selects Simplified (zh-CN / zh-SG) or Traditional (zh-TW / zh-HK / zh-MO).
    ///
    /// The last two are fallbacks for hosts that run plugin code on a thread whose CurrentUICulture is
    /// not the Chinese display language (reported on a Chinese Windows with Chinese QuickLook, where the
    /// plugin UI came out English).
    /// </summary>
    public static class UiLanguageDetector
    {
        /// <summary>Primary language id (LANGID &amp; 0x3FF) for Chinese in Win32 LANGIDs.</summary>
        public const int PrimaryLanguageChinese = 0x04;

        // Win32 SUBLANG_CHINESE_* ids (the 6-bit sublanguage part of a LANGID).
        private const int SubLangChineseTraditional = 0x01; // zh-TW (0x0404)
        private const int SubLangChineseHongKong = 0x03;    // zh-HK (0x0C04)
        private const int SubLangChineseMacau = 0x05;       // zh-MO (0x1404)

        /// <summary>
        /// Detects the UI language from culture names and an optional Win32 LANGID.
        /// </summary>
        /// <param name="currentUiCultureName">Name of the current thread's UI culture (e.g. "zh-CN", may be null/empty).</param>
        /// <param name="installedUiCultureName">Name of the OS installed UI culture (may be null/empty).</param>
        /// <param name="userDefaultUiLanguageId">LANGID from GetUserDefaultUILanguage(), or null when unavailable.</param>
        public static UiLanguage Detect(string currentUiCultureName, string installedUiCultureName,
            int? userDefaultUiLanguageId)
        {
            UiLanguage variant;
            if (TryGetChineseVariant(currentUiCultureName, out variant))
                return variant;
            if (TryGetChineseVariant(installedUiCultureName, out variant))
                return variant;
            if (userDefaultUiLanguageId.HasValue && IsChineseLangId(userDefaultUiLanguageId.Value))
            {
                return IsTraditionalChineseLangId(userDefaultUiLanguageId.Value)
                    ? UiLanguage.ChineseTraditional
                    : UiLanguage.Chinese;
            }
            return UiLanguage.English;
        }

        /// <summary>
        /// True when a culture name is a Chinese culture ("zh", "zh-CN", "zh-TW", "zh-Hans-CN", ...).
        /// </summary>
        public static bool IsChineseCulture(string cultureName)
        {
            UiLanguage variant;
            return TryGetChineseVariant(cultureName, out variant);
        }

        /// <summary>
        /// Returns the Simplified or Traditional variant for a Chinese culture name, or false when the
        /// name is empty / not Chinese.
        /// Traditional: zh-TW, zh-HK, zh-MO, zh-Hant*, zh-CHT. Everything else Chinese
        /// ("zh", zh-CN, zh-SG, zh-Hans*, zh-CHS) is Simplified.
        /// </summary>
        public static bool TryGetChineseVariant(string cultureName, out UiLanguage variant)
        {
            variant = UiLanguage.English;
            if (string.IsNullOrWhiteSpace(cultureName))
                return false;

            string name = cultureName.Trim();
            CultureInfo culture = null;
            try
            {
                culture = CultureInfo.GetCultureInfo(name);
            }
            catch (CultureNotFoundException)
            {
                // Unknown name on this OS: fall back to the name itself.
            }
            catch (ArgumentException)
            {
                // Malformed name: fall back to the name itself.
            }

            bool chinese;
            if (culture != null)
                chinese = string.Equals(culture.TwoLetterISOLanguageName, "zh", StringComparison.OrdinalIgnoreCase);
            else
                chinese = name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            if (!chinese)
                return false;

            string normalized = (culture != null ? culture.Name : name).Replace('_', '-').ToLowerInvariant();
            variant = IsTraditionalCultureName(normalized) ? UiLanguage.ChineseTraditional : UiLanguage.Chinese;
            return true;
        }

        private static bool IsTraditionalCultureName(string lowerName)
        {
            if (lowerName.Contains("-hant"))
                return true;
            if (lowerName.Contains("-hans"))
                return false;
            if (lowerName.StartsWith("zh-cht"))
                return true;
            if (lowerName.StartsWith("zh-chs"))
                return false;

            // Region subtags: Taiwan, Hong Kong, Macau use Traditional Chinese.
            string[] parts = lowerName.Split('-');
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[i] == "tw" || parts[i] == "hk" || parts[i] == "mo")
                    return true;
            }
            return false;
        }

        /// <summary>
        /// True when a Win32 LANGID is a Chinese language (primary language id 0x04).
        /// </summary>
        public static bool IsChineseLangId(int langId)
        {
            if (langId < 0 || langId > 0xFFFF)
                return false;
            return (langId & 0x3FF) == PrimaryLanguageChinese;
        }

        /// <summary>
        /// True when a Win32 LANGID is Traditional Chinese: zh-TW (0x0404), zh-HK (0x0C04) or zh-MO (0x1404).
        /// zh-CN (0x0804) and zh-SG (0x1004) are Simplified.
        /// </summary>
        public static bool IsTraditionalChineseLangId(int langId)
        {
            if (!IsChineseLangId(langId))
                return false;
            int subLang = (langId >> 10) & 0x3F;
            return subLang == SubLangChineseTraditional ||
                   subLang == SubLangChineseHongKong ||
                   subLang == SubLangChineseMacau;
        }
    }
}
