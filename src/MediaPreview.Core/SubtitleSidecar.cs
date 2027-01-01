using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaPreview.Core
{
    /// <summary>One subtitle file found next to a video, with the language guessed from its name.</summary>
    public sealed class SubtitleFile
    {
        public string Path { get; }
        public string LanguageCode { get; }
        public string LanguageName { get; }

        public SubtitleFile(string path, string languageCode, string languageName)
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

    public sealed class SubtitleCue
    {
        public TimeSpan Start { get; }
        public TimeSpan End { get; }
        public string Text { get; }

        public SubtitleCue(TimeSpan start, TimeSpan end, string text)
        {
            Start = start;
            End = end;
            Text = text ?? string.Empty;
        }
    }

    /// <summary>
    /// External subtitle discovery and parsing for Video Pro: finds subtitle files that share the
    /// video's base name (movie.srt, movie.zh.srt, movie.en.ass ...) and parses SRT, WebVTT and
    /// SubStation Alpha (ASS/SSA) cues. Pure C# so it is covered by the cross-platform tests.
    /// </summary>
    public static class SubtitleSidecar
    {
        private static readonly string[] Extensions = { ".srt", ".ass", ".ssa", ".vtt" };

        private static readonly Dictionary<string, string> Languages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "zh", "中文" }, { "chi", "中文" }, { "zho", "中文" }, { "chs", "简体中文" }, { "zh-cn", "简体中文" },
            { "zh-hans", "简体中文" }, { "cht", "繁體中文" }, { "zh-tw", "繁體中文" }, { "zh-hk", "繁體中文" },
            { "zh-hant", "繁體中文" }, { "en", "English" }, { "eng", "English" }, { "ja", "日本語" }, { "jpn", "日本語" },
            { "jp", "日本語" }, { "ko", "한국어" }, { "kor", "한국어" }, { "fr", "Français" }, { "fre", "Français" },
            { "fra", "Français" }, { "de", "Deutsch" }, { "ger", "Deutsch" }, { "deu", "Deutsch" },
            { "es", "Español" }, { "spa", "Español" }, { "ru", "Русский" }, { "rus", "Русский" },
            { "it", "Italiano" }, { "ita", "Italiano" }, { "pt", "Português" }, { "por", "Português" },
            { "ar", "العربية" }, { "ara", "العربية" }, { "th", "ไทย" }, { "tha", "ไทย" },
        };

        /// <summary>
        /// Subtitle files for <paramref name="videoPath"/> in the same folder: the exact base name
        /// first, then language-suffixed names (movie.zh.srt), ordered by language then name.
        /// </summary>
        public static IList<SubtitleFile> Discover(string videoPath)
        {
            var found = new List<SubtitleFile>();
            if (string.IsNullOrEmpty(videoPath))
                return found;
            try
            {
                string directory = System.IO.Path.GetDirectoryName(videoPath);
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                    return found;
                string baseName = System.IO.Path.GetFileNameWithoutExtension(videoPath);
                foreach (string file in Directory.GetFiles(directory))
                {
                    string extension = System.IO.Path.GetExtension(file);
                    if (Array.FindIndex(Extensions, e => e.Equals(extension, StringComparison.OrdinalIgnoreCase)) < 0)
                        continue;
                    string name = System.IO.Path.GetFileNameWithoutExtension(file);
                    if (!name.StartsWith(baseName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    string suffix = name.Substring(baseName.Length);
                    if (suffix.Length == 0)
                    {
                        found.Add(new SubtitleFile(file, string.Empty, string.Empty));
                        continue;
                    }
                    if (suffix[0] != '.' && suffix[0] != '_' && suffix[0] != '-' && suffix[0] != ' ')
                        continue;                              // movie2.srt is another video's subtitle
                    string code = suffix.Trim('.', '_', '-', ' ').ToLowerInvariant();
                    string language;
                    if (!Languages.TryGetValue(code, out language))
                    {
                        // Accept region-tagged codes like zh-cn (folded above) or languages we list by prefix.
                        string primary = code.Split('-', '_')[0];
                        if (!Languages.TryGetValue(primary, out language))
                            language = code.Length > 0 ? code : string.Empty;
                    }
                    found.Add(new SubtitleFile(file, code, language));
                }
                found.Sort((a, b) =>
                {
                    int byLanguage = string.Compare(a.LanguageName, b.LanguageName, StringComparison.OrdinalIgnoreCase);
                    return byLanguage != 0 ? byLanguage : string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
                });
            }
            catch (IOException)
            {
                // Unreadable folder: no sidecar subtitles.
            }
            catch (UnauthorizedAccessException)
            {
            }
            return found;
        }

        /// <summary>Picks the subtitle whose language suffix matches the UI language, if any.</summary>
        public static SubtitleFile Preferred(IList<SubtitleFile> files, UiLanguage language)
        {
            if (files == null || files.Count == 0)
                return null;
            if (language != null)
            {
                bool traditional = language.IsTraditionalChinese;
                bool simplified = language.IsSimplifiedChinese;
                foreach (SubtitleFile file in files)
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
            foreach (SubtitleFile file in files)
                if (string.IsNullOrEmpty(file.LanguageCode))
                    return file;
            return files[0];
        }

        /// <summary>Reads and parses a subtitle file by extension (SRT, WebVTT, ASS/SSA).</summary>
        public static IList<SubtitleCue> ParseFile(string path)
        {
            try
            {
                string text = File.ReadAllText(path, DetectEncoding(path));
                return Parse(text, System.IO.Path.GetExtension(path));
            }
            catch (IOException)
            {
                return new List<SubtitleCue>();
            }
            catch (UnauthorizedAccessException)
            {
                return new List<SubtitleCue>();
            }
        }

        public static IList<SubtitleCue> Parse(string text, string extension)
        {
            if (string.IsNullOrEmpty(text))
                return new List<SubtitleCue>();
            string ext = (extension ?? string.Empty).ToLowerInvariant();
            if (ext == ".ass" || ext == ".ssa")
                return ParseAss(text);
            return ParseSrt(text);
        }

        private static readonly Regex SrtTime = new Regex(
            @"(?:(?<h>\d{1,2}):)?(?<m>\d{1,2}):(?<s>\d{2})[,.](?<ms>\d{1,3})\s*-->\s*(?:(?<h2>\d{1,2}):)?(?<m2>\d{1,2}):(?<s2>\d{2})[,.](?<ms2>\d{1,3})",
            RegexOptions.Compiled);

        private static IList<SubtitleCue> ParseSrt(string text)
        {
            var cues = new List<SubtitleCue>();
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int i = 0;
            while (i < lines.Length)
            {
                Match match = SrtTime.Match(lines[i]);
                if (!match.Success)
                {
                    i++;
                    continue;
                }
                TimeSpan start = Time(match.Groups["h"].Value, match.Groups["m"].Value, match.Groups["s"].Value, match.Groups["ms"].Value);
                TimeSpan end = Time(match.Groups["h2"].Value, match.Groups["m2"].Value, match.Groups["s2"].Value, match.Groups["ms2"].Value);
                i++;
                var body = new StringBuilder();
                while (i < lines.Length && lines[i].Trim().Length > 0 && !SrtTime.IsMatch(lines[i]))
                {
                    if (body.Length > 0)
                        body.Append('\n');
                    body.Append(CleanText(lines[i]));
                    i++;
                }
                string cueText = body.ToString().Trim();
                if (cueText.Length > 0)
                    cues.Add(new SubtitleCue(start, end, cueText));
            }
            return cues;
        }

        private static readonly Regex AssDialogue = new Regex(@"^Dialogue:\s*(?<layer>[^,]*),(?<start>[^,]*),(?<end>[^,]*),(?<style>[^,]*),(?<name>[^,]*),(?<marginl>[^,]*),(?<marginr>[^,]*),(?<marginv>[^,]*),(?<effect>[^,]*),(?<text>.*)$", RegexOptions.Compiled);

        private static IList<SubtitleCue> ParseAss(string text)
        {
            var cues = new List<SubtitleCue>();
            foreach (string raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                Match match = AssDialogue.Match(raw.Trim());
                if (!match.Success)
                    continue;
                TimeSpan start, end;
                if (!TryAssTime(match.Groups["start"].Value, out start) || !TryAssTime(match.Groups["end"].Value, out end))
                    continue;
                string body = match.Groups["text"].Value.Replace("\\N", "\n").Replace("\\n", "\n").Replace("\\h", " ");
                body = CleanText(body);
                if (body.Trim().Length > 0)
                    cues.Add(new SubtitleCue(start, end, body.Trim()));
            }
            cues.Sort((a, b) => a.Start.CompareTo(b.Start));
            return cues;
        }

        private static bool TryAssTime(string value, out TimeSpan time)
        {
            time = TimeSpan.Zero;
            string[] parts = (value ?? string.Empty).Trim().Split(':');
            if (parts.Length != 3)
                return false;
            double hours, minutes, seconds;
            if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out hours) ||
                !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out minutes) ||
                !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
                return false;
            time = TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
            return true;
        }

        private static TimeSpan Time(string h, string m, string s, string ms)
        {
            int milli = ms.Length == 1 ? int.Parse(ms) * 100 : ms.Length == 2 ? int.Parse(ms) * 10 : int.Parse(ms);
            int hours = string.IsNullOrEmpty(h) ? 0 : int.Parse(h);
            return new TimeSpan(0, hours, int.Parse(m), int.Parse(s), milli);
        }

        private static string CleanText(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;
            string text = Regex.Replace(value, @"\{[^}]*\}", string.Empty);              // ASS override tags
            text = Regex.Replace(text, @"<[^>]+>", string.Empty);                    // HTML-like SRT/VTT tags
            return text.Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">");
        }

        /// <summary>Text of the cue at <paramref name="position"/> (empty when none is active).</summary>
        public static string CueTextAt(IList<SubtitleCue> cues, TimeSpan position)
        {
            if (cues == null || cues.Count == 0)
                return string.Empty;
            string active = string.Empty;
            foreach (SubtitleCue cue in cues)
            {
                if (cue.Start > position)
                    break;
                if (position <= cue.End)
                {
                    active = active.Length == 0 ? cue.Text : active + "\n" + cue.Text;
                }
            }
            return active;
        }

        private static Encoding DetectEncoding(string path)
        {
            try
            {
                byte[] head = new byte[4];
                using (FileStream stream = File.OpenRead(path))
                {
                    int read = stream.Read(head, 0, head.Length);
                    if (read >= 2 && head[0] == 0xFF && head[1] == 0xFE)
                        return Encoding.Unicode;
                    if (read >= 2 && head[0] == 0xFE && head[1] == 0xFF)
                        return Encoding.BigEndianUnicode;
                    if (read >= 3 && head[0] == 0xEF && head[1] == 0xBB && head[2] == 0xBF)
                        return new UTF8Encoding(false);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            return new UTF8Encoding(false);
        }
    }
}
