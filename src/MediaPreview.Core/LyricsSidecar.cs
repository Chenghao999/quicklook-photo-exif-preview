using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaPreview.Core
{
    public sealed class LyricsFile
    {
        public string Path { get; }
        public string LanguageCode { get; }
        public string LanguageName { get; }

        public LyricsFile(string path, string languageCode, string languageName)
        {
            Path = path;
            LanguageCode = languageCode ?? string.Empty;
            LanguageName = languageName ?? string.Empty;
        }

        public string DisplayName
        {
            get
            {
                string name = System.IO.Path.GetFileName(Path);
                return string.IsNullOrEmpty(LanguageName) ? name : LanguageName + " · " + name;
            }
        }
    }

    public sealed class LyricsLine
    {
        public TimeSpan Time { get; }
        public string Text { get; }

        public LyricsLine(TimeSpan time, string text)
        {
            Time = time;
            Text = text ?? string.Empty;
        }
    }

    /// <summary>
    /// External lyrics discovery and parsing for Audio Pro: finds .lrc files next to the audio
    /// file (same base name, or language-suffixed such as song.zh.lrc) and parses LRC timestamps.
    /// </summary>
    public static class LyricsSidecar
    {
        private static readonly Dictionary<string, string> Languages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "zh", "中文" }, { "chi", "中文" }, { "zho", "中文" }, { "chs", "简体中文" }, { "zh-cn", "简体中文" },
            { "zh-hans", "简体中文" }, { "cht", "繁體中文" }, { "zh-tw", "繁體中文" }, { "zh-hk", "繁體中文" },
            { "zh-hant", "繁體中文" }, { "en", "English" }, { "eng", "English" }, { "ja", "日本語" }, { "jpn", "日本語" },
            { "ko", "한국어" }, { "kor", "한국어" }, { "fr", "Français" }, { "de", "Deutsch" }, { "es", "Español" },
            { "ru", "Русский" }, { "it", "Italiano" }, { "pt", "Português" }, { "ar", "العربية" },
        };

        /// <summary>.lrc files for <paramref name="audioPath"/> in the same folder (same base name or language-suffixed).</summary>
        public static IList<LyricsFile> Discover(string audioPath)
        {
            var found = new List<LyricsFile>();
            if (string.IsNullOrEmpty(audioPath))
                return found;
            try
            {
                string directory = System.IO.Path.GetDirectoryName(audioPath);
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                    return found;
                string baseName = System.IO.Path.GetFileNameWithoutExtension(audioPath);
                foreach (string file in Directory.GetFiles(directory))
                {
                    if (!System.IO.Path.GetExtension(file).Equals(".lrc", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string name = System.IO.Path.GetFileNameWithoutExtension(file);
                    if (!name.StartsWith(baseName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    string suffix = name.Substring(baseName.Length);
                    if (suffix.Length == 0)
                    {
                        found.Add(new LyricsFile(file, string.Empty, string.Empty));
                        continue;
                    }
                    if (suffix[0] != '.' && suffix[0] != '_' && suffix[0] != '-' && suffix[0] != ' ')
                        continue;
                    string code = suffix.Trim('.', '_', '-', ' ').ToLowerInvariant();
                    string language;
                    if (!Languages.TryGetValue(code, out language))
                    {
                        string primary = code.Split('-', '_')[0];
                        if (!Languages.TryGetValue(primary, out language))
                            language = code;
                    }
                    found.Add(new LyricsFile(file, code, language));
                }
                found.Sort((a, b) =>
                {
                    int byLanguage = string.Compare(a.LanguageName, b.LanguageName, StringComparison.OrdinalIgnoreCase);
                    return byLanguage != 0 ? byLanguage : string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
                });
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            return found;
        }

        /// <summary>Lyrics file matching the UI language, else the plain same-name file, else the first.</summary>
        public static LyricsFile Preferred(IList<LyricsFile> files, UiLanguage language)
        {
            if (files == null || files.Count == 0)
                return null;
            if (language != null)
            {
                bool traditional = language.IsTraditionalChinese;
                bool simplified = language.IsSimplifiedChinese;
                foreach (LyricsFile file in files)
                {
                    string code = file.LanguageCode ?? string.Empty;
                    if (traditional && (code.StartsWith("zh-tw", StringComparison.OrdinalIgnoreCase) || code.StartsWith("zh-hk", StringComparison.OrdinalIgnoreCase) || code == "cht" || code.StartsWith("zh-hant", StringComparison.OrdinalIgnoreCase)))
                        return file;
                    if (simplified && (code.StartsWith("zh-cn", StringComparison.OrdinalIgnoreCase) || code == "chs" || code.StartsWith("zh-hans", StringComparison.OrdinalIgnoreCase)
                                       || code == "zh" || code == "chi" || code == "zho"))
                        return file;
                    if (!simplified && !traditional && code.StartsWith(language.Locale, StringComparison.OrdinalIgnoreCase))
                        return file;
                }
            }
            foreach (LyricsFile file in files)
                if (string.IsNullOrEmpty(file.LanguageCode))
                    return file;
            return files[0];
        }

        private static readonly Regex TimeTag = new Regex(@"\[(?<m>\d{1,3}):(?<s>\d{1,2})(?:[.:](?<ms>\d{1,3}))?\]", RegexOptions.Compiled);

        /// <summary>Parses LRC text into timestamped lines (plain lines without timestamps get Time = 0).</summary>
        public static IList<LyricsLine> Parse(string text)
        {
            var lines = new List<LyricsLine>();
            var plain = new List<LyricsLine>();
            if (string.IsNullOrEmpty(text))
                return lines;
            foreach (string raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0)
                    continue;
                if (line.StartsWith("[ti:") || line.StartsWith("[ar:") || line.StartsWith("[al:") || line.StartsWith("[by:")
                    || line.StartsWith("[offset:") || line.StartsWith("[re:") || line.StartsWith("[ve:"))
                    continue;
                MatchCollection matches = TimeTag.Matches(line);
                if (matches.Count == 0)
                {
                    plain.Add(new LyricsLine(TimeSpan.Zero, line));
                    continue;
                }
                string body = TimeTag.Replace(line, string.Empty).Trim();
                if (body.Length == 0)
                    continue;
                foreach (Match match in matches)
                {
                    int minutes = int.Parse(match.Groups["m"].Value);
                    int seconds = int.Parse(match.Groups["s"].Value);
                    int fraction = 0;
                    if (match.Groups["ms"].Success)
                    {
                        string ms = match.Groups["ms"].Value;
                        fraction = ms.Length == 1 ? int.Parse(ms) * 100 : ms.Length == 2 ? int.Parse(ms) * 10 : int.Parse(ms);
                    }
                    lines.Add(new LyricsLine(new TimeSpan(0, 0, minutes, seconds, fraction), body));
                }
            }
            if (lines.Count == 0)
                return plain;                       // plain-text lyrics without timestamps
            lines.Sort((a, b) => a.Time.CompareTo(b.Time));
            return lines;
        }

        public static IList<LyricsLine> ParseFile(string path)
        {
            try
            {
                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (IOException)
            {
                return new List<LyricsLine>();
            }
            catch (UnauthorizedAccessException)
            {
                return new List<LyricsLine>();
            }
        }

        /// <summary>Index of the line active at <paramref name="position"/> (last line whose time is not after it), or -1.</summary>
        public static int ActiveLine(IList<LyricsLine> lines, TimeSpan position)
        {
            if (lines == null || lines.Count == 0)
                return -1;
            int active = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Time <= position)
                    active = i;
                else
                    break;
            }
            return active;
        }
    }
}
