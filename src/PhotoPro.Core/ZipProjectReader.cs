using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace PhotoPro.Core
{
    /// <summary>Preview data extracted from zip-based design documents (Krita .kra, Sketch .sketch).</summary>
    public sealed class ZipProjectReadResult
    {
        /// <summary>Preview image bytes: PNG (both formats store a rendered preview).</summary>
        public byte[] ImageBytes { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int? LayerCount { get; set; }
        public string CreatorTool { get; set; }
        public string Warning { get; set; }

        public bool HasPreview
        {
            get { return ImageBytes != null && ImageBytes.Length > 8; }
        }
    }

    /// <summary>
    /// Extracts the rendered preview stored inside zip-based design documents:
    /// Krita (.kra: mergedimage.png / preview.png + maindoc.xml) and
    /// Sketch (.sketch: previews/preview.png + meta.json).
    /// </summary>
    public static class ZipProjectReader
    {
        private const long MaxEntryBytes = 32L * 1024 * 1024;

        public static ZipProjectReadResult Read(string path, PhotoKind kind)
        {
            var result = new ZipProjectReadResult();
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, false))
            {
                if (kind == PhotoKind.Krita)
                {
                    result.ImageBytes = ReadEntry(archive, "mergedimage.png") ?? ReadEntry(archive, "preview.png");
                    string doc = ReadTextEntry(archive, "maindoc.xml");
                    if (!string.IsNullOrEmpty(doc))
                    {
                        int w, h, layers;
                        if (TryXmlInt(doc, "width", out w)) result.Width = w;
                        if (TryXmlInt(doc, "height", out h)) result.Height = h;
                        layers = Regex.Matches(doc, "<layer[\\s>]", RegexOptions.IgnoreCase).Count;
                        if (layers > 0)
                            result.LayerCount = layers;
                        Match creator = Regex.Match(doc, "editor=\"([^\"]+)\"", RegexOptions.IgnoreCase);
                        if (creator.Success)
                            result.CreatorTool = "Krita " + creator.Groups[1].Value;
                    }
                }
                else if (kind == PhotoKind.Sketch)
                {
                    result.ImageBytes = ReadEntry(archive, "previews/preview.png")
                                        ?? ReadEntry(archive, "preview.png")
                                        ?? ReadEntry(archive, "previews/preview.jpg");
                    string meta = ReadTextEntry(archive, "meta.json");
                    if (!string.IsNullOrEmpty(meta))
                    {
                        Match version = Regex.Match(meta, "\"appVersion\"\\s*:\\s*\"([^\"]+)\"");
                        if (version.Success)
                            result.CreatorTool = "Sketch " + version.Groups[1].Value;
                    }
                }
                else
                {
                    throw new InvalidDataException("Not a supported zip project file.");
                }
            }

            if (result.ImageBytes != null)
            {
                int width, height;
                ReadImageSize(result.ImageBytes, out width, out height);
                result.Width = width;
                result.Height = height;
            }
            if (!result.HasPreview)
                result.Warning = "No embedded preview image was found in the document.";
            return result;
        }

        private static byte[] ReadEntry(ZipArchive archive, string name)
        {
            var entry = archive.GetEntry(name);
            if (entry == null || entry.Length <= 0 || entry.Length > MaxEntryBytes)
                return null;
            using (var input = entry.Open())
            using (var buffer = new MemoryStream())
            {
                input.CopyTo(buffer);
                return buffer.ToArray();
            }
        }

        private static string ReadTextEntry(ZipArchive archive, string name)
        {
            var bytes = ReadEntry(archive, name);
            if (bytes == null)
                return null;
            try
            {
                return Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return null;
            }
        }

        private static bool TryXmlInt(string xml, string attribute, out int value)
        {
            value = 0;
            Match match = Regex.Match(xml, "\\b" + attribute + "=\"(\\d+)\"");
            return match.Success && int.TryParse(match.Groups[1].Value, out value) && value > 0;
        }

        internal static void ReadImageSize(byte[] data, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data == null || data.Length < 24)
                return;
            // PNG: IHDR chunk starts at byte 8, width/height are big-endian 32-bit at 16/20.
            if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
            {
                width = (data[16] << 24) | (data[17] << 16) | (data[18] << 8) | data[19];
                height = (data[20] << 24) | (data[21] << 16) | (data[22] << 8) | data[23];
                return;
            }
            // JPEG: scan for a SOF marker.
            if (data[0] == 0xFF && data[1] == 0xD8)
            {
                int i = 2;
                while (i + 4 <= data.Length)
                {
                    if (data[i] != 0xFF)
                    {
                        i++;
                        continue;
                    }
                    byte marker = data[i + 1];
                    i += 2;
                    if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                        continue;
                    if (marker == 0xD9 || marker == 0xDA || i + 2 > data.Length)
                        break;
                    int segment = (data[i] << 8) | data[i + 1];
                    if (segment < 2)
                        break;
                    if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                    {
                        if (i + 7 <= data.Length)
                        {
                            height = (data[i + 3] << 8) | data[i + 4];
                            width = (data[i + 5] << 8) | data[i + 6];
                        }
                        return;
                    }
                    i += segment;
                }
            }
        }
    }
}
