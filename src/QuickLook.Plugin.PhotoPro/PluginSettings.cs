using System.IO;
using QuickLook.Common.Helpers;

namespace QuickLook.Plugin.PhotoPro
{
    /// <summary>
    /// Per-user plugin preferences kept through QuickLook's SettingHelper, stored in
    /// %AppData%\pooi.moe\QuickLook\QuickLook.Plugin.PhotoPro.config (portable: UserData\).
    /// </summary>
    internal static class PluginSettings
    {
        private const string Domain = "QuickLook.Plugin.PhotoPro";
        private const string LegacyDomain = "QuickLook.Plugin.PhotoExifPreview";
        private const string ShowInfoPanelKey = "ShowInfoPanel";
        private const string ShowHistogramKey = "ShowHistogram";
        private const string HistogramColorKey = "HistogramColor";

        /// <summary>
        /// Copies the pre-Photo Pro settings file (QuickLook.Plugin.PhotoExifPreview.config) to the new
        /// domain once, so panel / histogram preferences survive the rename.
        /// </summary>
        public static void MigrateLegacySettings()
        {
            try
            {
                string dir = SettingHelper.LocalDataPath;
                string legacy = Path.Combine(dir, LegacyDomain + ".config");
                string current = Path.Combine(dir, Domain + ".config");
                if (!File.Exists(current) && File.Exists(legacy))
                    File.Copy(legacy, current, false);
            }
            catch
            {
                // Missing host helper or read-only profile: defaults are used.
            }
        }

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

        /// <summary>Whether the RGB / luminance histogram overlay is shown; toggled with H or the button.</summary>
        public static bool ShowHistogram
        {
            get
            {
                try
                {
                    return SettingHelper.Get(ShowHistogramKey, false, Domain);
                }
                catch
                {
                    return false;
                }
            }
        }

        public static void SetShowHistogram(bool value)
        {
            try
            {
                SettingHelper.Set(ShowHistogramKey, value, Domain);
            }
            catch
            {
                // Read-only profile or missing host helper: the toggle still works for this preview.
            }
        }

        /// <summary>Histogram colour mode: true = RGB + luminance (color), false = luminance only (white).</summary>
        public static bool HistogramColor
        {
            get
            {
                try
                {
                    return SettingHelper.Get(HistogramColorKey, true, Domain);
                }
                catch
                {
                    return true;
                }
            }
        }

        public static void SetHistogramColor(bool value)
        {
            try
            {
                SettingHelper.Set(HistogramColorKey, value, Domain);
            }
            catch
            {
                // Read-only profile or missing host helper: the toggle still works for this preview.
            }
        }
    }
}
