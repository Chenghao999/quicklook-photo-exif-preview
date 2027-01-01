using QuickLook.Common.Helpers;

namespace QuickLook.Plugin.VideoPro
{
    /// <summary>
    /// Per-user plugin preferences kept through QuickLook's SettingHelper, stored in
    /// %AppData%\pooi.moe\QuickLook\QuickLook.Plugin.VideoPro.config (portable: UserData\).
    /// Same layout as Photo Pro; the info-panel toggle will be used once playback is implemented.
    /// </summary>
    internal static class PluginSettings
    {
        private const string Domain = "QuickLook.Plugin.VideoPro";
        private const string ShowInfoPanelKey = "ShowInfoPanel";

        /// <summary>Whether the metadata panel is shown; toggled with the H key.</summary>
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
