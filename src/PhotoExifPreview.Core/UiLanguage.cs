namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Languages the plugin UI and EXIF panel can be displayed in. QuickLook's UI language follows
    /// CultureInfo.CurrentUICulture (the Windows display language): Simplified Chinese cultures get
    /// Simplified Chinese, Traditional Chinese cultures (zh-TW / zh-HK / zh-MO / zh-Hant*) get
    /// Traditional Chinese, everything else falls back to English.
    /// </summary>
    public enum UiLanguage
    {
        Chinese = 0,
        English = 1,
        ChineseTraditional = 2,
    }

    public static class Localized
    {
        public static string Pick(UiLanguage language, string zh, string en)
        {
            switch (language)
            {
                case UiLanguage.English:
                    return en;
                case UiLanguage.ChineseTraditional:
                    return ChineseTraditional.FromSimplified(zh);
                default:
                    return zh;
            }
        }
    }
}
