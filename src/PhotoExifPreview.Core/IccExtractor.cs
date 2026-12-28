using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Extracts embedded ICC profiles from common photo containers without decoding the image:
    /// JPEG APP2 "ICC_PROFILE" segments and ISO BMFF (HEIC/HEIF/AVIF) colr boxes (prof / rICC).
    /// </summary>
    public static class IccExtractor
    {
        private const int MaxPrefixBytes = 8 * 1024 * 1024;
        private static readonly byte[] IccProfileSignature = Encoding.ASCII.GetBytes("ICC_PROFILE\0");

        /// <summary>Reads a bounded prefix of the file and extracts its embedded ICC profile for the given kind.</summary>
        public static byte[] TryExtractFromFile(string path, PhotoKind kind)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;
            try
            {
                byte[] prefix;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                {
                    long remaining = stream.Length;
                    int toRead = (int)Math.Min(remaining, MaxPrefixBytes);
                    prefix = new byte[toRead];
                    int read = 0;
                    while (read < toRead)
                    {
                        int n = stream.Read(prefix, read, toRead - read);
                        if (n <= 0)
                            break;
                        read += n;
                    }
                    if (read != toRead)
                        Array.Resize(ref prefix, read);
                }
                if (prefix.Length == 0)
                    return null;
                if (kind == PhotoKind.Heif || kind == PhotoKind.Avif)
                    return TryExtractFromHeif(prefix);
                if (prefix.Length >= 2 && prefix[0] == 0xFF && prefix[1] == 0xD8)
                    return TryExtractFromJpeg(prefix);
                return null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Extracts the ICC profile from JPEG APP2 "ICC_PROFILE" segments (possibly split over several).</summary>
        public static byte[] TryExtractFromJpeg(byte[] jpeg)
        {
            if (jpeg == null || jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8)
                return null;

            var chunks = new SortedDictionary<int, byte[]>();
            int total = -1;
            int pos = 2;
            while (pos + 4 <= jpeg.Length)
            {
                if (jpeg[pos] != 0xFF)
                    break;
                // Skip fill bytes.
                while (pos < jpeg.Length && jpeg[pos] == 0xFF)
                    pos++;
                if (pos >= jpeg.Length)
                    break;
                int marker = jpeg[pos];
                pos++;
                if (marker == 0xD9 || marker == 0xDA) // EOI / SOS: header ended
                    break;
                if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                    continue; // standalone markers
                if (pos + 2 > jpeg.Length)
                    break;
                int length = (jpeg[pos] << 8) | jpeg[pos + 1];
                if (length < 2 || pos + length > jpeg.Length)
                    break;
                int dataStart = pos + 2;
                int dataLength = length - 2;
                if (marker == 0xE2 && dataLength > 14 && StartsWith(jpeg, dataStart, IccProfileSignature))
                {
                    int seq = jpeg[dataStart + 12];
                    int count = jpeg[dataStart + 13];
                    if (seq >= 1 && seq <= 255 && count >= 1 && count <= 255)
                    {
                        if (total <= 0)
                            total = count;
                        if (total == count)
                        {
                            int chunkLength = dataLength - 14;
                            var chunk = new byte[chunkLength];
                            Array.Copy(jpeg, dataStart + 14, chunk, 0, chunkLength);
                            chunks[seq - 1] = chunk;
                        }
                    }
                }
                pos += length;
            }

            if (total <= 0 || chunks.Count != total)
                return null;
            int combinedLength = 0;
            foreach (var chunk in chunks.Values)
                combinedLength += chunk.Length;
            var result = new byte[combinedLength];
            int offset = 0;
            foreach (var chunk in chunks.Values)
            {
                Array.Copy(chunk, 0, result, offset, chunk.Length);
                offset += chunk.Length;
            }
            return IsLikelyIcc(result) ? result : null;
        }

        /// <summary>Extracts an ICC profile from an ISO BMFF (HEIC/HEIF/AVIF) colr box with type prof or rICC.</summary>
        public static byte[] TryExtractFromHeif(byte[] data)
        {
            if (data == null || data.Length < 16)
                return null;

            for (int i = 0; i + 8 <= data.Length; i++)
            {
                if (data[i + 4] != 'c' || data[i + 5] != 'o' || data[i + 6] != 'l' || data[i + 7] != 'r')
                    continue;
                uint size = ((uint)data[i] << 24) | ((uint)data[i + 1] << 16) | ((uint)data[i + 2] << 8) | data[i + 3];
                if (size < 12 || (long)i + size > data.Length)
                    continue;
                int payload = i + 8;
                int payloadLength = (int)size - 8;
                if (payload + 4 > data.Length)
                    continue;

                string boxType = Encoding.ASCII.GetString(data, payload, 4);
                byte[] profile = null;
                if (boxType == "prof")
                {
                    profile = new byte[payloadLength - 4];
                    Array.Copy(data, payload + 4, profile, 0, profile.Length);
                }
                else if (boxType == "rICC")
                {
                    profile = new byte[payloadLength - 4];
                    Array.Copy(data, payload + 4, profile, 0, profile.Length);
                }
                if (profile != null && IsLikelyIcc(profile))
                    return profile;
            }
            return null;
        }

        private static bool IsLikelyIcc(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 132)
                return false;
            return bytes[36] == 'a' && bytes[37] == 'c' && bytes[38] == 's' && bytes[39] == 'p';
        }

        private static bool StartsWith(byte[] data, int offset, byte[] prefix)
        {
            if (offset < 0 || offset + prefix.Length > data.Length)
                return false;
            for (int i = 0; i < prefix.Length; i++)
            {
                if (data[offset + i] != prefix[i])
                    return false;
            }
            return true;
        }
    }
}
