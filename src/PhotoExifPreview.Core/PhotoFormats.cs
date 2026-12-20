using System;
using System.Collections.Generic;
using System.IO;

namespace PhotoExifPreview.Core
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

        public static bool IsRawExtension(string extension)
        {
            return !string.IsNullOrEmpty(extension) && RawExtensions.Contains(extension);
        }

        public static bool IsSupportedExtension(string extension)
        {
            if (string.IsNullOrEmpty(extension))
                return false;
            return RawExtensions.Contains(extension) || StandardExtensions.Contains(extension);
        }

        public static PhotoKind GetKind(string path)
        {
            var ext = Path.GetExtension(path);
            if (IsRawExtension(ext))
                return PhotoKind.Raw;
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
                return Sniff(header, read);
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
                default: return string.IsNullOrEmpty(ext) ? "未知格式" : ext;
            }
        }
    }
}
