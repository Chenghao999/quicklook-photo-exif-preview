using System;
using System.Collections.Generic;
using System.IO;

namespace MediaPreview.Core
{
    public enum MediaKind
    {
        Unknown = 0,
        Video,
        Audio,
    }

    /// <summary>
    /// File-type routing for the Video Pro and Audio Pro plugins: which extensions each plugin
    /// claims. Content probing (container streams) will narrow this further before a file is
    /// accepted; an extension that is not in the matching set is never claimed.
    ///
    /// The video list covers the containers handled by QuickLook's built-in VideoViewer
    /// (MediaInfo/LAV Filters), VideoConMiniaturas (FFmpeg), AlphaVideoViewer and SphereViewer.
    /// The audio list covers the built-in VideoViewer, AudioViewer and TrackerPlayer. 360° proxies
    /// (.lrv) stay with Photo Pro's 360° view.
    /// </summary>
    public static class MediaFormats
    {
        /// <summary>Video extensions claimed by Video Pro.</summary>
        private static readonly HashSet<string> VideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // MP4 family (built-in VideoViewer, VideoConMiniaturas, AlphaVideoViewer)
            ".mp4", ".m4v", ".mov", ".qt", ".3gp", ".3g2", ".3gpp", ".3gpp2",
            // Matroska / WebM
            ".mkv", ".webm", ".ogv", ".ogm",
            // AVI / Windows Media
            ".avi", ".wmv", ".asf", ".dvr-ms", ".wtv", ".divx", ".xvid",
            // Flash
            ".flv", ".f4v",
            // MPEG program / transport streams
            ".mpg", ".mpeg", ".mpe", ".mpv", ".m1v", ".m2v", ".vob", ".evo",
            ".ts", ".mts", ".m2ts", ".m2t", ".tp", ".trp",
            // Broadcast / editing / other containers
            ".mxf", ".dv", ".amv", ".mtv", ".gxf",
            // RealMedia
            ".rm", ".rmvb",
            // Insta360 spherical video (Photo Pro's 360° view claims .lrv at priority 30)
            ".insv",
        };

        /// <summary>Audio extensions claimed by Audio Pro.</summary>
        private static readonly HashSet<string> AudioExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Lossy / lossless music (built-in VideoViewer, AudioViewer)
            ".mp3", ".flac", ".wav", ".aac", ".m4a", ".m4b",
            ".ogg", ".oga", ".opus", ".spx",
            ".wma", ".ape", ".alac", ".wv", ".mpc", ".tta", ".tak",
            ".aif", ".aiff", ".aifc", ".caf", ".au", ".snd", ".voc",
            // Surround / cinema audio
            ".ac3", ".eac3", ".dts", ".mp2", ".mka",
            // MIDI and tracker modules (TrackerPlayer)
            ".mid", ".midi",
            ".mod", ".s3m", ".xm", ".it", ".669", ".stm", ".mtm",
            // DSD
            ".dsf", ".dff",
        };

        public static MediaKind Classify(string path)
        {
            if (string.IsNullOrEmpty(path))
                return MediaKind.Unknown;
            string extension;
            try
            {
                extension = Path.GetExtension(path);
            }
            catch (ArgumentException)
            {
                return MediaKind.Unknown;
            }
            if (string.IsNullOrEmpty(extension))
                return MediaKind.Unknown;
            if (VideoExtensions.Contains(extension))
                return MediaKind.Video;
            if (AudioExtensions.Contains(extension))
                return MediaKind.Audio;
            return MediaKind.Unknown;
        }

        public static bool IsVideo(string path)
        {
            return Classify(path) == MediaKind.Video;
        }

        public static bool IsAudio(string path)
        {
            return Classify(path) == MediaKind.Audio;
        }

        /// <summary>True when <paramref name="path"/> is a file (not a folder) claimed by <paramref name="kind"/>.</summary>
        public static bool CanHandle(string path, MediaKind kind)
        {
            if (kind == MediaKind.Unknown || string.IsNullOrEmpty(path) || Directory.Exists(path))
                return false;
            if (Classify(path) != kind)
                return false;
            if (kind == MediaKind.Video && NeedsStreamSniffing(path) && !IsMpegTransportStream(path))
                return false;
            return true;
        }

        /// <summary>
        /// .ts and .mts are also TypeScript source files; only claim them when the file really has
        /// MPEG-TS sync bytes (same guard as VideoConMiniaturas).
        /// </summary>
        private static bool NeedsStreamSniffing(string path)
        {
            string extension;
            try
            {
                extension = Path.GetExtension(path);
            }
            catch (ArgumentException)
            {
                return false;
            }
            return extension.Equals(".ts", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".mts", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsMpegTransportStream(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return false;
                using (FileStream stream = File.OpenRead(path))
                {
                    byte[] probe = new byte[512];
                    int read = stream.Read(probe, 0, probe.Length);
                    if (read < 189)
                        return false;
                    // MPEG-TS packets are 188 bytes and start with 0x47; M2TS adds a 4-byte prefix.
                    bool plain = probe[0] == 0x47 && probe[188] == 0x47;
                    bool prefixed = read >= 197 && probe[4] == 0x47 && probe[196] == 0x47;
                    return plain || prefixed;
                }
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        public static IReadOnlyCollection<string> Extensions(MediaKind kind)
        {
            if (kind == MediaKind.Video)
                return VideoExtensions;
            if (kind == MediaKind.Audio)
                return AudioExtensions;
            return Array.Empty<string>();
        }
    }
}
