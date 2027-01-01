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
    /// </summary>
    public static class MediaFormats
    {
        /// <summary>Video extensions claimed by Video Pro (common containers; .lrv stays with Photo Pro's 360° view).</summary>
        private static readonly HashSet<string> VideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".m4v", ".mov",
            ".mkv", ".webm",
            ".avi", ".wmv", ".asf",
            ".flv", ".f4v",
            ".ts", ".mts", ".m2ts",
            ".mpg", ".mpeg", ".m2v", ".vob",
            ".3gp", ".3g2",
            ".ogv", ".rm", ".rmvb",
            ".insv",
        };

        /// <summary>Audio extensions claimed by Audio Pro.</summary>
        private static readonly HashSet<string> AudioExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp3", ".flac", ".wav",
            ".aac", ".m4a",
            ".ogg", ".oga", ".opus",
            ".wma", ".ape", ".alac", ".mka",
            ".aif", ".aiff", ".caf",
            ".mid", ".midi",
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
            return Classify(path) == kind;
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
