using QuickLook.Common.Helpers;

namespace QuickLook.Plugin.PhotoExifPreview
{
    /// <summary>
    /// Follows QuickLook's app theme: the host's "AppTheme" setting (0 = Auto, 1 = Light, 2 = Dark)
    /// when present, otherwise the Windows apps theme (OSThemeHelper). Defaults to dark when the
    /// host helpers are unavailable.
    /// </summary>
    internal static class UiTheme
    {
        public static bool IsDark()
        {
            try
            {
                int mode = 0;
                try
                {
                    mode = SettingHelper.Get("AppTheme", 0, "QuickLook");
                }
                catch
                {
                    mode = 0;
                }
                if (mode == 1)
                    return false;
                if (mode == 2)
                    return true;
                try
                {
                    return OSThemeHelper.AppsUseDarkTheme();
                }
                catch
                {
                    return true;
                }
            }
            catch
            {
                return true;
            }
        }
    }
}
