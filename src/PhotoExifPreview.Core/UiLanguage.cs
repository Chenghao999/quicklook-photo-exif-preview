namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Languages the plugin UI and EXIF panel can be displayed in. QuickLook's UI language follows
    /// CultureInfo.CurrentUICulture (the Windows display language); Chinese culture gets Chinese,
    /// everything else falls back to English.
    /// </summary>
    public enum UiLanguage
    {
        Chinese = 0,
        English = 1,
    }

    public static class Localized
    {
        public static string Pick(UiLanguage language, string zh, string en)
        {
            return language == UiLanguage.English ? en : zh;
        }
    }
}
