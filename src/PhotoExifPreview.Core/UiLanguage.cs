using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml.Linq;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// A display language context: a locale name (e.g. "zh-CN", "en", "ja-JP", "de-DE") plus an
    /// injected lookup function that maps a translation key (see <see cref="LocKeys"/>) to text.
    /// Core code never contains UI strings; the plugin supplies QuickLook's TranslationHelper, the
    /// CLI/tests supply <see cref="TranslationLoader"/>. The static instances (Chinese / English /
    /// ChineseTraditional) load the bundled Translations.config so existing callers and tests can
    /// keep using them.
    /// </summary>
    public sealed class UiLanguage
    {
        private readonly Func<string, string> _get;

        public UiLanguage(string locale, Func<string, string> get, bool simplifiedChinese = false, bool traditionalChinese = false)
        {
            Locale = string.IsNullOrEmpty(locale) ? "en" : locale;
            _get = get ?? (id => id);
            IsSimplifiedChinese = simplifiedChinese;
            IsTraditionalChinese = traditionalChinese;
        }

        /// <summary>Locale name used for cache keys and diagnostics (e.g. "zh-CN", "ja-JP").</summary>
        public string Locale { get; }

        public bool IsSimplifiedChinese { get; }
        public bool IsTraditionalChinese { get; }

        /// <summary>Looks up a translation key; falls back to the key itself when missing.</summary>
        public string Get(string key)
        {
            try
            {
                var value = _get(key);
                return string.IsNullOrEmpty(value) ? key : value;
            }
            catch
            {
                return key;
            }
        }

        /// <summary>Creates a language context for any locale with an injected localizer.</summary>
        public static UiLanguage Create(string locale, Func<string, string> get)
        {
            bool traditional = IsTraditionalChineseName(locale);
            bool simplified = !traditional && IsSimplifiedChineseName(locale);
            return new UiLanguage(locale, get, simplified, traditional);
        }

        public static UiLanguage Chinese { get; } =
            new UiLanguage("zh-CN", TranslationLoader.ForDefault("zh-CN"), true, false);

        public static UiLanguage English { get; } =
            new UiLanguage("en", TranslationLoader.ForDefault("en"), false, false);

        public static UiLanguage ChineseTraditional { get; } =
            new UiLanguage("zh-TW", TranslationLoader.ForDefault("zh-TW"), false, true);

        /// <summary>Creates Chinese/Traditional/English context from a locale name (for cache hits etc.).</summary>
        public static UiLanguage FromLocale(string locale, Func<string, string> get = null)
        {
            string name = locale ?? "en";
            return Create(name, get ?? TranslationLoader.ForDefault(name));
        }

        internal static bool IsTraditionalChineseName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.Trim();
            if (n.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("zh-CHT", StringComparison.OrdinalIgnoreCase))
                return true;
            try { return CultureInfo.GetCultureInfo(n).IetfLanguageTag.IndexOf("Hant", StringComparison.OrdinalIgnoreCase) >= 0; }
            catch { return false; }
        }

        internal static bool IsSimplifiedChineseName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string n = name.Trim();
            return n.Equals("zh", StringComparison.OrdinalIgnoreCase) ||
                   n.Equals("zh-CN", StringComparison.OrdinalIgnoreCase) ||
                   n.Equals("zh-SG", StringComparison.OrdinalIgnoreCase) ||
                   n.Equals("zh-CHS", StringComparison.OrdinalIgnoreCase) ||
                   n.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase) ||
                   n.StartsWith("zh-", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Loads Translations.config (same XML layout as QuickLook's) and resolves keys with the same
    /// fallback order as QuickLook.Common's TranslationHelper: exact locale → parent language → en → key.
    /// Used by the CLI, tests and the static UiLanguage defaults; the WPF plugin uses
    /// QuickLook.Common.Helpers.TranslationHelper directly with the plugin's own Translations.config.
    /// </summary>
    public static class TranslationLoader
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Dictionary<string, Dictionary<string, string>>> Cache =
            new Dictionary<string, Dictionary<string, Dictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);
        private static string _configPath;

        public static string ConfigPath
        {
            get { lock (Gate) return _configPath ?? (_configPath = FindConfigFile()); }
            set { lock (Gate) { _configPath = value; } }
        }

        public static Func<string, string> ForDefault(string locale)
        {
            return id => Translate(locale, id, ConfigPath);
        }

        public static Func<string, string> FromFile(string file, string locale)
        {
            return id => Translate(locale, id, file);
        }

        public static string Translate(string locale, string key, string file = null)
        {
            if (string.IsNullOrEmpty(key))
                return string.Empty;
            string path = string.IsNullOrEmpty(file) ? ConfigPath : file;
            var languages = Load(path);
            if (languages == null)
                return key;

            string loc = string.IsNullOrEmpty(locale) ? "en" : locale.Trim();
            string value;
            if (TryLookup(languages, loc, key, out value))
                return value;
            int dash = loc.IndexOf('-');
            if (dash > 0 && TryLookup(languages, loc.Substring(0, dash), key, out value))
                return value;
            if (TryLookup(languages, "en", key, out value))
                return value;
            return key;
        }

        private static bool TryLookup(Dictionary<string, Dictionary<string, string>> languages, string lang, string key, out string value)
        {
            Dictionary<string, string> table;
            if (languages.TryGetValue(lang, out table) && table.TryGetValue(key, out value) && value.Length > 0)
                return true;
            value = null;
            return false;
        }

        private static Dictionary<string, Dictionary<string, string>> Load(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file))
                return null;
            lock (Gate)
            {
                Dictionary<string, Dictionary<string, string>> cached;
                if (Cache.TryGetValue(file, out cached))
                    return cached;
                try
                {
                    var doc = XDocument.Load(file);
                    var root = doc.Root;
                    var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                    if (root != null)
                    {
                        foreach (var lang in root.Elements())
                        {
                            var table = new Dictionary<string, string>(StringComparer.Ordinal);
                            foreach (var item in lang.Elements())
                                table[item.Name.LocalName] = item.Value;
                            result[lang.Name.LocalName] = table;
                        }
                    }
                    Cache[file] = result;
                    return result;
                }
                catch
                {
                    return null;
                }
            }
        }

        private static string FindConfigFile()
        {
            var candidates = new List<string>();
            try
            {
                string dir = AppContext.BaseDirectory;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    candidates.Add(Path.Combine(dir, "Translations.config"));
                    candidates.Add(Path.Combine(dir, "src", "QuickLook.Plugin.PhotoExifPreview", "Translations.config"));
                    var parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }
            catch
            {
                // ignore
            }
            try
            {
                string cwd = Directory.GetCurrentDirectory();
                for (int i = 0; i < 6 && !string.IsNullOrEmpty(cwd); i++)
                {
                    candidates.Add(Path.Combine(cwd, "Translations.config"));
                    candidates.Add(Path.Combine(cwd, "src", "QuickLook.Plugin.PhotoExifPreview", "Translations.config"));
                    var parent = Directory.GetParent(cwd);
                    cwd = parent != null ? parent.FullName : null;
                }
            }
            catch
            {
                // ignore
            }
            foreach (var c in candidates)
            {
                try { if (File.Exists(c)) return c; } catch { }
            }
            return Path.Combine(AppContext.BaseDirectory, "Translations.config");
        }
    }
}
