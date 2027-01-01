using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using QuickLook.MediaInfo;
using QuickLook.MediaInfo.Core;

namespace QuickLook.Plugin.AudioPro
{
    /// <summary>
    /// Audio tags, cover art and technical data: TagLibSharp reads tags / cover / embedded lyrics,
    /// MediaInfoLib reads container / codec / bitrate / sample rate / bit depth / channels.
    /// </summary>
    internal sealed class AudioInfo
    {
        public string Title = "";
        public string Artist = "";
        public string Album = "";
        public string AlbumArtist = "";
        public string Year = "";
        public string Genre = "";
        public string Track = "";
        public string Disc = "";
        public string Composer = "";
        public string Comment = "";
        public string Format = "—";
        public string Codec = "—";
        public string Duration = "—";
        public string BitRate = "—";
        public string SampleRate = "—";
        public string BitDepth = "—";
        public string Channels = "—";
        public string ChannelLayout = "—";
        public string FileSize = "—";
        public string LyricsText = "";
        public byte[] CoverBytes;

        public static string NativeDirectory()
        {
            string baseDir = Path.GetDirectoryName(typeof(AudioInfo).Assembly.Location) ?? ".";
            string arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? string.Empty;
            string archW6432 = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ?? string.Empty;
            bool arm64 = arch.IndexOf("ARM64", StringComparison.OrdinalIgnoreCase) >= 0
                         || archW6432.IndexOf("ARM64", StringComparison.OrdinalIgnoreCase) >= 0;
            string rid = arm64 ? "win-arm64" : (Environment.Is64BitProcess ? "win-x64" : "win-x86");
            return Path.Combine(baseDir, "runtimes", rid, "native");
        }

        public static AudioInfo Read(string path)
        {
            var info = new AudioInfo();
            ReadTags(path, info);
            ReadTechnical(path, info);
            return info;
        }

        private static void ReadTags(string path, AudioInfo info)
        {
            try
            {
                using (TagLib.File file = TagLib.File.Create(path))
                {
                    TagLib.Tag tag = file.Tag;
                    if (tag != null)
                    {
                        info.Title = tag.Title ?? "";
                        info.Artist = tag.FirstPerformer ?? "";
                        info.Album = tag.Album ?? "";
                        info.AlbumArtist = tag.FirstAlbumArtist ?? "";
                        info.Year = tag.Year > 0 ? tag.Year.ToString(CultureInfo.InvariantCulture) : "";
                        info.Genre = tag.FirstGenre ?? "";
                        info.Track = tag.Track > 0 ? tag.Track.ToString(CultureInfo.InvariantCulture) : "";
                        info.Disc = tag.Disc > 0 ? tag.Disc.ToString(CultureInfo.InvariantCulture) : "";
                        info.Composer = tag.FirstComposer ?? "";
                        info.Comment = tag.Comment ?? "";
                        try { info.LyricsText = tag.Lyrics ?? ""; } catch (Exception) { }
                        if (tag.Pictures != null && tag.Pictures.Length > 0 && tag.Pictures[0].Data != null)
                            info.CoverBytes = tag.Pictures[0].Data.Data;
                    }
                    if (string.IsNullOrEmpty(info.Duration) && file.Properties != null && file.Properties.Duration > TimeSpan.Zero)
                        info.Duration = FormatDuration(file.Properties.Duration);
                }
            }
            catch (Exception)
            {
                // Unsupported format or damaged tags: MediaInfo below still fills what it can.
            }
        }

        private static void ReadTechnical(string path, AudioInfo info)
        {
            try
            {
                using (var media = new MediaInfoNative(NativeDirectory()))
                {
                    if (media.Open(path) == 0)
                        return;
                    string format = media.Get(StreamKind.General, 0, "Format");
                    string profile = media.Get(StreamKind.General, 0, "Format_Profile");
                    info.Format = Combine(format, profile);
                    info.Duration = FormatDuration(ParseDurationMs(media.Get(StreamKind.General, 0, "Duration")));
                    info.FileSize = FormatSize(media.Get(StreamKind.General, 0, "FileSize"));
                    info.BitRate = FormatRate(media.Get(StreamKind.General, 0, "OverallBitRate"));
                    if (media.CountGet(StreamKind.Audio) > 0)
                    {
                        string codec = media.Get(StreamKind.Audio, 0, "Format");
                        string codecProfile = media.Get(StreamKind.Audio, 0, "Format_Profile");
                        info.Codec = Combine(codec, codecProfile);
                        string rate = media.Get(StreamKind.Audio, 0, "SamplingRate");
                        if (rate.Length > 0 && double.TryParse(rate, NumberStyles.Float, CultureInfo.InvariantCulture, out double hz))
                            info.SampleRate = (hz / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + " kHz";
                        string depth = media.Get(StreamKind.Audio, 0, "BitDepth");
                        if (depth.Length > 0)
                            info.BitDepth = depth + " bit";
                        string channels = media.Get(StreamKind.Audio, 0, "ChannelLayout");
                        string channelCount = media.Get(StreamKind.Audio, 0, "Channels");
                        if (channels.Length > 0)
                            info.ChannelLayout = channels;
                        if (channelCount.Length > 0)
                            info.Channels = channelCount;
                        string bitrate = media.Get(StreamKind.Audio, 0, "BitRate");
                        if (bitrate.Length > 0)
                            info.BitRate = FormatRate(bitrate);
                        if (string.IsNullOrEmpty(info.Title))
                            info.Title = media.Get(StreamKind.General, 0, "Title");
                        if (string.IsNullOrEmpty(info.Artist))
                            info.Artist = media.Get(StreamKind.General, 0, "Performer");
                        if (string.IsNullOrEmpty(info.Album))
                            info.Album = media.Get(StreamKind.General, 0, "Album");
                        if (string.IsNullOrEmpty(info.LyricsText))
                            info.LyricsText = media.Get(StreamKind.General, 0, "Lyrics");
                    }
                    media.Close();
                }
            }
            catch (Exception)
            {
            }
        }

        public List<KeyValuePair<string, string>> Lines(string tagsLabel, string technicalLabel)
        {
            var list = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Title", Pick(Title)),
                new KeyValuePair<string, string>("Artist", Pick(Artist)),
                new KeyValuePair<string, string>("Album", Pick(Album)),
                new KeyValuePair<string, string>("Album artist", Pick(AlbumArtist)),
                new KeyValuePair<string, string>("Year", Pick(Year)),
                new KeyValuePair<string, string>("Genre", Pick(Genre)),
                new KeyValuePair<string, string>("Track", Pick(Track)),
                new KeyValuePair<string, string>("Disc", Pick(Disc)),
                new KeyValuePair<string, string>("Composer", Pick(Composer)),
                new KeyValuePair<string, string>("Comment", Pick(Comment)),
                new KeyValuePair<string, string>("Format", Format),
                new KeyValuePair<string, string>("Codec", Codec),
                new KeyValuePair<string, string>("Duration", Duration),
                new KeyValuePair<string, string>("Bitrate", BitRate),
                new KeyValuePair<string, string>("Sample rate", SampleRate),
                new KeyValuePair<string, string>("Bit depth", BitDepth),
                new KeyValuePair<string, string>("Channels", ChannelLayout == "—" ? Channels : Channels + " (" + ChannelLayout + ")"),
                new KeyValuePair<string, string>("File size", FileSize),
            };
            return list;
        }

        private static string Pick(string value)
        {
            return string.IsNullOrEmpty(value) ? "—" : value;
        }

        private static string Combine(string a, string b)
        {
            if (string.IsNullOrEmpty(a))
                return string.IsNullOrEmpty(b) ? "—" : b;
            return string.IsNullOrEmpty(b) ? a : a + " (" + b + ")";
        }

        private static double ParseDurationMs(string milliseconds)
        {
            double ms;
            return double.TryParse(milliseconds, NumberStyles.Float, CultureInfo.InvariantCulture, out ms) ? ms : 0;
        }

        private static string FormatDuration(double milliseconds)
        {
            if (milliseconds <= 0)
                return "—";
            return FormatDuration(TimeSpan.FromMilliseconds(milliseconds));
        }

        private static string FormatDuration(TimeSpan span)
        {
            return span.TotalHours >= 1
                ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", (int)span.TotalHours, span.Minutes, span.Seconds)
                : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", span.Minutes, span.Seconds);
        }

        private static string FormatSize(string bytes)
        {
            double value;
            if (!double.TryParse(bytes, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || value <= 0)
                return "—";
            if (value >= 1024 * 1024 * 1024)
                return (value / (1024 * 1024 * 1024)).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
            if (value >= 1024 * 1024)
                return (value / (1024 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            return (value / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
        }

        private static string FormatRate(string bitsPerSecond)
        {
            double value;
            if (!double.TryParse(bitsPerSecond, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || value <= 0)
                return "—";
            if (value >= 1e6)
                return (value / 1e6).ToString("0.##", CultureInfo.InvariantCulture) + " Mbps";
            if (value >= 1e3)
                return (value / 1e3).ToString("0.#", CultureInfo.InvariantCulture) + " kbps";
            return value.ToString("0", CultureInfo.InvariantCulture) + " bps";
        }
    }
}
