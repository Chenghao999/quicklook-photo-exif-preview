using QuickLook.Common.Helpers;

namespace QuickLook.Plugin.PhotoExifPreview
{
    /// <summary>
    /// Per-user plugin preferences kept through QuickLook's SettingHelper, stored in
    /// %AppData%\pooi.moe\QuickLook\QuickLook.Plugin.PhotoExifPreview.config (portable: UserData\).
    /// </summary>
    internal static class PluginSettings
    {
        private const string Domain = "QuickLook.Plugin.PhotoExifPreview";
        private const string ShowInfoPanelKey = "ShowInfoPanel";

        /// <summary>Whether the EXIF panel is shown; toggled with the I key / the top-right button.</summary>
        public static bool ShowInfoPanel
        {
            get
            {
                try
                {
                    return SettingHelper.Get(ShowInfoPanelKey, true, Domain);
                }
                catch
                {
                    return true;
                }
            }
        }

        public static void SetShowInfoPanel(bool value)
        {
            try
            {
                SettingHelper.Set(ShowInfoPanelKey, value, Domain);
            }
            catch
            {
                // Read-only profile or missing host helper: the toggle still works for this preview.
            }
        }
    }
}
