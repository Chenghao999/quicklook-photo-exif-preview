using System;
using System.Collections.Generic;
using System.IO;

namespace PhotoPro.Core
{
    public enum PhotoKind
    {
        Unknown = 0,
        Jpeg,
        Png,
        Tiff,
        Bmp,
        Gif,
        Webp,
        Heif,
        Avif,
        Raw,
        /// <summary>Photoshop document (.psd / .psb).</summary>
        Psd,
        /// <summary>Adobe Illustrator document (.ai, PDF-compatible).</summary>
        Illustrator,
        /// <summary>Lightroom catalog database (.lrcat, SQLite).</summary>
        LightroomCatalog,
        /// <summary>Krita document (.kra, zip with mergedimage.png).</summary>
        Krita,
        /// <summary>Sketch document (.sketch, zip with previews/preview.png).</summary>
        Sketch,
    }

    /// <summary>
    /// File-type routing for the plugin: which extensions we claim and how to sniff files without one.
    /// </summary>
    public static class PhotoFormats
    {
        // Sony first (ARW is the primary target), then the other camera makers.
        private static readonly HashSet<string> RawExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".arw", ".sr2", ".srf",
            ".cr2", ".cr3", ".crw",
            ".nef", ".nrw",
            ".raf",
            ".rw2", ".raw",
            ".orf",
            ".pef",
            ".srw",
            ".rwl",
            ".3fr", ".fff",
            ".iiq", ".mos", ".mef",
            ".erf", ".mrw", ".dcr", ".kdc",
            ".dng",
        };

        private static readonly HashSet<string> StandardExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".jpe", ".jfif",
            ".png",
            ".tif", ".tiff",
            ".bmp",
            ".gif",
            ".webp",
            ".heic", ".heif", ".hif",
            ".avif",
        };

        // Design / editing project files: read-only document previews and document metadata.
        private static readonly Dictionary<string, PhotoKind> ProjectExtensions =
            new Dictionary<string, PhotoKind>(StringComparer.OrdinalIgnoreCase)
            {
                { ".psd", PhotoKind.Psd }, { ".psb", PhotoKind.Psd }, { ".psdt", PhotoKind.Psd },
                { ".ai", PhotoKind.Illustrator },
                { ".lrcat", PhotoKind.LightroomCatalog },
                { ".kra", PhotoKind.Krita },
                { ".sketch", PhotoKind.Sketch },
            };

        public static bool IsRawExtension(string extension)
        {
            return !string.IsNullOrEmpty(extension) && RawExtensions.Contains(extension);
        }

        public static bool IsProjectExtension(string extension)
        {
            return !string.IsNullOrEmpty(extension) && ProjectExtensions.ContainsKey(extension);
        }

        /// <summary>True for design / editing project files (PSD, PSB, AI, LRCAT, KRA, SKETCH).</summary>
        public static bool IsProjectKind(PhotoKind kind)
        {
            return kind == PhotoKind.Psd || kind == PhotoKind.Illustrator || kind == PhotoKind.LightroomCatalog ||
                   kind == PhotoKind.Krita || kind == PhotoKind.Sketch;
        }

        public static PhotoKind GetProjectKind(string extension)
        {
            PhotoKind kind;
            return !string.IsNullOrEmpty(extension) && ProjectExtensions.TryGetValue(extension, out kind)
                ? kind
                : PhotoKind.Unknown;
        }

        public static bool IsSupportedExtension(string extension)
        {
            if (string.IsNullOrEmpty(extension))
                return false;
            return RawExtensions.Contains(extension) || StandardExtensions.Contains(extension) ||
                   ProjectExtensions.ContainsKey(extension);
        }

        public static PhotoKind GetKind(string path)
        {
            var ext = Path.GetExtension(path);
            if (IsRawExtension(ext))
                return PhotoKind.Raw;
            PhotoKind projectKind;
            if (ProjectExtensions.TryGetValue(ext, out projectKind))
                return projectKind;
            switch (ext.ToLowerInvariant())
            {
                case ".jpg":
                case ".jpeg":
                case ".jpe":
                case ".jfif":
                    return PhotoKind.Jpeg;
                case ".png":
                    return PhotoKind.Png;
                case ".tif":
                case ".tiff":
                    return PhotoKind.Tiff;
                case ".bmp":
                    return PhotoKind.Bmp;
                case ".gif":
                    return PhotoKind.Gif;
                case ".webp":
                    return PhotoKind.Webp;
                case ".heic":
                case ".heif":
                case ".hif":
                    return PhotoKind.Heif;
                case ".avif":
                    return PhotoKind.Avif;
                default:
                    return SniffKind(path);
            }
        }

        /// <summary>
        /// Called by QuickLook for every plugin in priority order, so it must stay cheap.
        /// </summary>
        public static bool CanHandle(string path)
        {
            if (string.IsNullOrEmpty(path) || Directory.Exists(path))
                return false;
            if (!File.Exists(path))
                return false;

            var ext = Path.GetExtension(path);
            if (!string.IsNullOrEmpty(ext))
                return IsSupportedExtension(ext);

            // No extension: check magic numbers, like QuickLook's own ImageViewer does.
            return SniffKind(path) != PhotoKind.Unknown;
        }

        /// <summary>
        /// Detect the format from the first bytes of the file.
        /// </summary>
        public static PhotoKind SniffKind(string path)
        {
            try
            {
                var header = new byte[16];
                int read;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    read = stream.Read(header, 0, header.Length);
                }
                var kind = Sniff(header, read);
                // A bare SQLite database is only claimed when it is actually a Lightroom catalog.
                if (kind == PhotoKind.LightroomCatalog &&
                    !string.Equals(Path.GetExtension(path), ".lrcat", StringComparison.OrdinalIgnoreCase))
                    return PhotoKind.Unknown;
                return kind;
            }
            catch
            {
                return PhotoKind.Unknown;
            }
        }

        public static PhotoKind Sniff(byte[] data, int length)
        {
            if (data == null || length < 4)
                return PhotoKind.Unknown;

            if (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return PhotoKind.Jpeg;
            if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
                return PhotoKind.Png;
            if (data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38)
                return PhotoKind.Gif;
            if (data[0] == 0x42 && data[1] == 0x4D)
                return PhotoKind.Bmp;

            // "II*\0" / "MM\0*" TIFF family (ARW, CR2, NEF, DNG, ...).
            if ((data[0] == 0x49 && data[1] == 0x49 && data[2] == 0x2A && data[3] == 0x00) ||
                (data[0] == 0x4D && data[1] == 0x4D && data[2] == 0x00 && data[3] == 0x2A))
                return PhotoKind.Tiff;

            // Olympus ORF ("IIRO", "IIRS", "MMOR").
            if (length >= 4 &&
                ((data[0] == 0x49 && data[1] == 0x49 && data[2] == 0x52 && (data[3] == 0x4F || data[3] == 0x53)) ||
                 (data[0] == 0x4D && data[1] == 0x4D && data[2] == 0x4F && data[3] == 0x52)))
                return PhotoKind.Raw;

            // Panasonic RW2 ("IIU\0").
            if (data[0] == 0x49 && data[1] == 0x49 && data[2] == 0x55 && data[3] == 0x00)
                return PhotoKind.Raw;

            // Fujifilm RAF.
            if (length >= 16 && data[0] == 0x46 && data[1] == 0x55 && data[2] == 0x4A && data[3] == 0x49)
                return PhotoKind.Raw;

            // ISO BMFF containers: HEIF/AVIF/CR3.
            if (length >= 12 && data[4] == 0x66 && data[5] == 0x74 && data[6] == 0x79 && data[7] == 0x70)
            {
                var brand = System.Text.Encoding.ASCII.GetString(data, 8, 4).ToLowerInvariant();
                if (brand == "crx ")
                    return PhotoKind.Raw;
                if (brand == "avif" || brand == "avis")
                    return PhotoKind.Avif;
                if (brand == "heic" || brand == "heix" || brand == "hevc" || brand == "hevx" ||
                    brand == "heim" || brand == "heis" || brand == "hevm" || brand == "hevs" ||
                    brand == "mif1" || brand == "msf1")
                    return PhotoKind.Heif;
            }

            // Photoshop "8BPS".
            if (length >= 4 && data[0] == 0x38 && data[1] == 0x42 && data[2] == 0x50 && data[3] == 0x53)
                return PhotoKind.Psd;

            // SQLite database header ("SQLite format 3\0"): Lightroom catalogs (.lrcat).
            if (length >= 16 && data[0] == 0x53 && data[1] == 0x51 && data[2] == 0x4C && data[3] == 0x69 &&
                data[4] == 0x74 && data[5] == 0x65 && data[6] == 0x20 && data[7] == 0x66 &&
                data[8] == 0x6F && data[9] == 0x72 && data[10] == 0x6D && data[11] == 0x61 &&
                data[12] == 0x74 && data[13] == 0x20 && data[14] == 0x33 && data[15] == 0x00)
                return PhotoKind.LightroomCatalog;

            // RIFF....WEBP
            if (length >= 12 && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46 &&
                data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
                return PhotoKind.Webp;

            return PhotoKind.Unknown;
        }

        public static bool IsRaw(PhotoKind kind)
        {
            return kind == PhotoKind.Raw;
        }

        public static string DescribeKind(PhotoKind kind, string path)
        {
            var ext = Path.GetExtension(path ?? string.Empty).TrimStart('.').ToUpperInvariant();
            switch (kind)
            {
                case PhotoKind.Raw:
                    return string.IsNullOrEmpty(ext) ? "RAW" : ext + " · RAW";
                case PhotoKind.Jpeg: return "JPEG";
                case PhotoKind.Png: return "PNG";
                case PhotoKind.Tiff: return "TIFF";
                case PhotoKind.Bmp: return "BMP";
                case PhotoKind.Gif: return "GIF";
                case PhotoKind.Webp: return "WebP";
                case PhotoKind.Heif: return "HEIF / HEIC";
                case PhotoKind.Avif: return "AVIF";
                case PhotoKind.Psd: return ext == "PSB" ? "PSB · Photoshop" : ext == "PSDT" ? "PSDT · Photoshop" : "PSD · Photoshop";
                case PhotoKind.Illustrator: return "AI · Illustrator";
                case PhotoKind.LightroomCatalog: return "LRCAT · Lightroom";
                case PhotoKind.Krita: return "KRA · Krita";
                case PhotoKind.Sketch: return "SKETCH · Sketch";
                default: return string.IsNullOrEmpty(ext) ? "未知格式" : ext;
            }
        }
    }
}
