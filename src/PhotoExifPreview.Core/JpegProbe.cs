using System;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Tiny JPEG header reader: SOF dimensions and the EXIF orientation of an embedded JPEG.
    /// </summary>
    public static class JpegProbe
    {
        public static bool IsJpeg(byte[] data, int offset, int count)
        {
            return data != null && count >= 3 && offset >= 0 && offset + 3 <= data.Length &&
                   data[offset] == 0xFF && data[offset + 1] == 0xD8 && data[offset + 2] == 0xFF;
        }

        /// <summary>
        /// Reads the frame size from the first SOF marker.
        /// </summary>
        public static bool TryGetSize(byte[] data, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (data == null || data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
                return false;

            int i = 2;
            while (i + 3 < data.Length)
            {
                if (data[i] != 0xFF)
                {
                    i++;
                    continue;
                }

                byte marker = data[i + 1];
                if (marker == 0xFF)
                {
                    i++;
                    continue;
                }

                if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    i += 2;
                    continue;
                }

                if (marker == 0xD9 || marker == 0xDA)
                    break;

                if (i + 4 > data.Length)
                    break;

                int length = (data[i + 2] << 8) | data[i + 3];
                if (length < 2 || i + 2 + length > data.Length)
                    break;

                bool isSof = marker >= 0xC0 && marker <= 0xCF &&
                             marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (isSof && length >= 7)
                {
                    height = (data[i + 5] << 8) | data[i + 6];
                    width = (data[i + 7] << 8) | data[i + 8];
                    return width > 0 && height > 0;
                }

                i += 2 + length;
            }

            return false;
        }

        /// <summary>
        /// Returns the EXIF orientation (1-8) stored in this JPEG's own APP1 segment, or 1.
        /// </summary>
        public static int GetOrientation(byte[] data, int length = -1)
        {
            if (data == null)
                return 1;
            if (length < 0 || length > data.Length)
                length = data.Length;
            if (length < 4 || data[0] != 0xFF || data[1] != 0xD8)
                return 1;

            int i = 2;
            while (i + 4 <= length)
            {
                if (data[i] != 0xFF)
                {
                    i++;
                    continue;
                }

                byte marker = data[i + 1];
                if (marker == 0xFF)
                {
                    i++;
                    continue;
                }

                if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    i += 2;
                    continue;
                }

                if (marker == 0xD9 || marker == 0xDA)
                    break;

                int segLength = (data[i + 2] << 8) | data[i + 3];
                if (segLength < 2 || i + 2 + segLength > length)
                    break;

                if (marker == 0xE1 && segLength >= 16 &&
                    data[i + 4] == 0x45 && data[i + 5] == 0x78 && data[i + 6] == 0x69 && data[i + 7] == 0x66 &&
                    data[i + 8] == 0x00 && data[i + 9] == 0x00)
                {
                    int orientation = ReadOrientationFromTiff(data, i + 10, i + 2 + segLength);
                    if (orientation >= 1 && orientation <= 8)
                        return orientation;
                }

                i += 2 + segLength;
            }

            return 1;
        }

        /// <summary>
        /// Reads tag 0x0112 (Orientation) from IFD0 of a TIFF structure starting at <paramref name="tiffStart"/>.
        /// </summary>
        internal static int ReadOrientationFromTiff(byte[] data, int tiffStart, int end)
        {
            try
            {
                if (tiffStart + 8 > end || tiffStart + 8 > data.Length)
                    return 1;

                bool little;
                if (data[tiffStart] == 0x49 && data[tiffStart + 1] == 0x49)
                    little = true;
                else if (data[tiffStart] == 0x4D && data[tiffStart + 1] == 0x4D)
                    little = false;
                else
                    return 1;

                if (ReadU16(data, tiffStart + 2, little) != 42)
                    return 1;

                uint ifd = ReadU32(data, tiffStart + 4, little);
                long pos = (long)tiffStart + ifd;
                if (pos < 0 || pos + 2 > end || pos + 2 > data.Length)
                    return 1;

                int count = ReadU16(data, (int)pos, little);
                pos += 2;
                for (int n = 0; n < count; n++)
                {
                    long entry = pos + n * 12L;
                    if (entry + 12 > end || entry + 12 > data.Length)
                        break;
                    int tag = ReadU16(data, (int)entry, little);
                    if (tag != 0x0112)
                        continue;
                    int type = ReadU16(data, (int)entry + 2, little);
                    uint valueCount = ReadU32(data, (int)entry + 4, little);
                    if (valueCount < 1)
                        return 1;
                    if (type == 3) // SHORT
                        return ReadU16(data, (int)entry + 8, little);
                    if (type == 4) // LONG
                        return (int)ReadU32(data, (int)entry + 8, little);
                    return 1;
                }
            }
            catch
            {
                // Malformed EXIF: treat as normal orientation.
            }

            return 1;
        }

        internal static int ReadU16(byte[] data, int offset, bool little)
        {
            if (little)
                return data[offset] | (data[offset + 1] << 8);
            return (data[offset] << 8) | data[offset + 1];
        }

        internal static uint ReadU32(byte[] data, int offset, bool little)
        {
            if (little)
                return (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));
            return (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);
        }
    }
}
