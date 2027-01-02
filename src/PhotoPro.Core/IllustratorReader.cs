using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace PhotoPro.Core
{
    /// <summary>
    /// Read-only reader for Adobe Illustrator documents (.ai) saved with PDF compatibility
    /// (the default since AI 9). Reads the XMP metadata packet and looks for the largest embedded
    /// JPEG image (DCTDecode XObject) to use as a preview. Vector artwork itself cannot be
    /// rasterised here: files without an embedded raster image return metadata only.
    /// Legacy EPS-based .ai files are not supported.
    /// </summary>
    public sealed class IllustratorReadResult
    {
        public bool IsPdfCompatible { get; set; }
        public byte[] JpegBytes { get; set; }
        public int PreviewWidth { get; set; }
        public int PreviewHeight { get; set; }
        public string XmpText { get; set; }
        public string Warning { get; set; }

        public bool HasPreview
        {
            get { return JpegBytes != null && JpegBytes.Length > 4; }
        }
    }

    public static class IllustratorReader
    {
        private const long MaxFileBytes = 256L * 1024 * 1024;

        public static bool IsPdfCompatibleAi(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var header = new byte[5];
                    int read = stream.Read(header, 0, 5);
                    return read == 5 && header[0] == '%' && header[1] == 'P' && header[2] == 'D' && header[3] == 'F' && header[4] == '-';
                }
            }
            catch
            {
                return false;
            }
        }

        public static IllustratorReadResult Read(string path)
        {
            var result = new IllustratorReadResult();
            var info = new FileInfo(path);
            if (!info.Exists)
                throw new FileNotFoundException("File not found.", path);
            if (info.Length < 8)
                throw new InvalidDataException("Illustrator file is empty.");
            if (info.Length > MaxFileBytes)
                throw new InvalidDataException("Illustrator file is too large to scan (" + info.Length + " bytes).");

            byte[] data = File.ReadAllBytes(path);
            if (data[0] != '%' || data[1] != 'P' || data[2] != 'D' || data[3] != 'F')
            {
                result.Warning = "Not a PDF-compatible Illustrator file (legacy EPS .ai is not supported).";
                return result;
            }
            result.IsPdfCompatible = true;
            result.XmpText = FindXmp(data) ?? FindCompressedXmp(data);
            FindLargestJpeg(data, result);
            return result;
        }

        private static string FindXmp(byte[] data)
        {
            // Look for the XMP packet without decoding the whole file as text.
            foreach (string open in new[] { "<x:xmpmeta", "<rdf:RDF" })
            {
                int start = IndexOf(data, Ascii(open), 0);
                if (start < 0)
                    continue;
                int end = IndexOf(data, Ascii("</x:xmpmeta>"), start);
                int length;
                if (end >= 0)
                {
                    length = end - start + "</x:xmpmeta>".Length;
                }
                else
                {
                    int rdfEnd = IndexOf(data, Ascii("</rdf:RDF>"), start);
                    if (rdfEnd < 0)
                        continue;
                    length = rdfEnd - start + "</rdf:RDF>".Length;
                }
                if (length > 4 * 1024 * 1024)
                    continue;
                return Encoding.UTF8.GetString(data, start, length);
            }
            return null;
        }

        /// <summary>
        /// Illustrator usually writes the XMP metadata stream compressed (FlateDecode). Find an
        /// XML metadata stream whose dictionary mentions Metadata/XML + FlateDecode, inflate it
        /// (bounded) and return the XMP packet.
        /// </summary>
        private static string FindCompressedXmp(byte[] data)
        {
            int search = 0;
            while (true)
            {
                int streamKeyword = IndexOf(data, Ascii("stream"), search);
                if (streamKeyword < 0)
                    break;
                search = streamKeyword + 6;
                if (streamKeyword >= 3 && data[streamKeyword - 3] == 'd' && data[streamKeyword - 2] == 'n' && data[streamKeyword - 1] == 'e')
                    continue;
                int dictStart = Math.Max(0, streamKeyword - 2048);
                string dict = Encoding.ASCII.GetString(data, dictStart, streamKeyword - dictStart);
                int dictOpen = dict.LastIndexOf("<<", StringComparison.Ordinal);
                if (dictOpen < 0)
                    continue;
                dict = dict.Substring(dictOpen);
                if (dict.IndexOf("/FlateDecode", StringComparison.Ordinal) < 0)
                    continue;
                if (dict.IndexOf("/Metadata", StringComparison.Ordinal) < 0 &&
                    dict.IndexOf("/XML", StringComparison.Ordinal) < 0)
                    continue;
                int dataStart = streamKeyword + 6;
                if (dataStart < data.Length && data[dataStart] == 0x0D) dataStart++;
                if (dataStart < data.Length && data[dataStart] == 0x0A) dataStart++;
                int end = IndexOf(data, Ascii("endstream"), dataStart);
                if (end < 0)
                    break;
                int length = end - dataStart;
                if (length < 4 || length > 64 * 1024 * 1024)
                {
                    search = end + 9;
                    continue;
                }
                try
                {
                    // zlib wrapper: skip the 2-byte header, then inflate the raw deflate stream.
                    using (var input = new MemoryStream(data, dataStart + 2, length - 2, false))
                    using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                    using (var output = new MemoryStream())
                    {
                        var buffer = new byte[16384];
                        int total = 0;
                        int read;
                        while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            output.Write(buffer, 0, read);
                            total += read;
                            if (total > 8 * 1024 * 1024)
                                break;
                        }
                        if (total > 0)
                        {
                            string text = Encoding.UTF8.GetString(output.GetBuffer(), 0, (int)output.Length);
                            if (text.IndexOf("<x:xmpmeta", StringComparison.Ordinal) >= 0 ||
                                text.IndexOf("<rdf:RDF", StringComparison.Ordinal) >= 0)
                            {
                                string packet = FindXmp(Encoding.UTF8.GetBytes(text));
                                if (packet != null)
                                    return packet;
                            }
                        }
                    }
                }
                catch
                {
                    // Not a valid zlib stream: keep scanning.
                }
                search = end + 9;
            }
            return null;
        }

        private static void FindLargestJpeg(byte[] data, IllustratorReadResult result)
        {
            // Scan for image XObject streams with the DCTDecode (JPEG) filter. The raw JPEG bytes
            // sit between "stream" and "endstream"; no PDF cross-reference parsing is needed.
            int search = 0;
            long bestScore = 0;
            while (true)
            {
                int streamKeyword = IndexOf(data, Ascii("stream"), search);
                if (streamKeyword < 0)
                    break;
                search = streamKeyword + 6;
                // Skip "endstream" occurrences.
                if (streamKeyword >= 3 && data[streamKeyword - 3] == 'd' && data[streamKeyword - 2] == 'n' && data[streamKeyword - 1] == 'e')
                    continue;
                int dictStart = Math.Max(0, streamKeyword - 2048);
                string dict = Encoding.ASCII.GetString(data, dictStart, streamKeyword - dictStart);
                int dictOpen = dict.LastIndexOf("<<", StringComparison.Ordinal);
                if (dictOpen < 0)
                    continue;
                dict = dict.Substring(dictOpen);
                if (dict.IndexOf("/DCTDecode", StringComparison.Ordinal) < 0)
                    continue;
                if (dict.IndexOf("/Image", StringComparison.Ordinal) < 0)
                    continue;
                int dataStart = streamKeyword + 6;
                if (dataStart < data.Length && data[dataStart] == 0x0D) dataStart++;
                if (dataStart < data.Length && data[dataStart] == 0x0A) dataStart++;
                int end = IndexOf(data, Ascii("endstream"), dataStart);
                if (end < 0)
                    break;
                int length = end - dataStart;
                // Trim the EOL before "endstream".
                while (length > 0 && (data[dataStart + length - 1] == 0x0A || data[dataStart + length - 1] == 0x0D))
                    length--;
                if (length < 4 || data[dataStart] != 0xFF || data[dataStart + 1] != 0xD8)
                    continue;
                int width = ParseDictInt(dict, "/Width");
                int height = ParseDictInt(dict, "/Height");
                if (width <= 0 || height <= 0)
                    JpegSize(data, dataStart, length, out width, out height);
                long score = (long)Math.Max(width, 1) * Math.Max(height, 1);
                if (score > bestScore)
                {
                    bestScore = score;
                    var jpeg = new byte[length];
                    Buffer.BlockCopy(data, dataStart, jpeg, 0, length);
                    result.JpegBytes = jpeg;
                    result.PreviewWidth = width;
                    result.PreviewHeight = height;
                }
                search = end + 9;
            }
        }

        private static int ParseDictInt(string dict, string key)
        {
            int index = dict.IndexOf(key, StringComparison.Ordinal);
            if (index < 0)
                return 0;
            index += key.Length;
            while (index < dict.Length && (dict[index] == ' ' || dict[index] == '\t' || dict[index] == '\r' || dict[index] == '\n'))
                index++;
            int start = index;
            while (index < dict.Length && dict[index] >= '0' && dict[index] <= '9')
                index++;
            if (index == start)
                return 0;
            int value;
            return int.TryParse(dict.Substring(start, index - start), out value) ? value : 0;
        }

        private static void JpegSize(byte[] data, int offset, int length, out int width, out int height)
        {
            width = 0;
            height = 0;
            int i = offset + 2;
            int end = offset + length;
            while (i + 4 <= end)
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
                if (marker == 0xD9 || marker == 0xDA)
                    break;
                if (i + 2 > end)
                    break;
                int segLength = (data[i] << 8) | data[i + 1];
                if (segLength < 2)
                    break;
                if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                {
                    if (i + 7 <= end)
                    {
                        height = (data[i + 3] << 8) | data[i + 4];
                        width = (data[i + 5] << 8) | data[i + 6];
                    }
                    return;
                }
                i += segLength;
            }
        }

        private static byte[] Ascii(string text)
        {
            return Encoding.ASCII.GetBytes(text);
        }

        private static int IndexOf(byte[] data, byte[] pattern, int start)
        {
            if (start < 0) start = 0;
            int last = data.Length - pattern.Length;
            for (int i = start; i <= last; i++)
            {
                int j = 0;
                while (j < pattern.Length && data[i + j] == pattern[j])
                    j++;
                if (j == pattern.Length)
                    return i;
            }
            return -1;
        }
    }
}
