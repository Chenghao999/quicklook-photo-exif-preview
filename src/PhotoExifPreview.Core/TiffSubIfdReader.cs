using System;
using System.IO;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// Reads the raw sensor bit depth from TIFF SubIFDs (tag 0x014A).
    ///
    /// MetadataExtractor exposes IFD0 and the Exif IFD but not SubIFDs. In Apple ProRAW DNG files
    /// IFD0 is only an 8-bit embedded preview while the real sensor data lives in a SubIFD (10-bit
    /// LinearRaw, JPEG XL compressed); Sony ARW stores the 14-bit sensor data in a SubIFD as well.
    /// </summary>
    public static class TiffSubIfdReader
    {
        private const int TagNewSubfileType = 0x00FE;
        private const int TagImageWidth = 0x0100;
        private const int TagImageLength = 0x0101;
        private const int TagBitsPerSample = 0x0102;
        private const int TagPhotometricInterpretation = 0x0106;
        private const int TagSubIfds = 0x014A;

        private const int PhotometricCfa = 32803;       // DNG CFA raw
        private const int PhotometricLinearRaw = 34892; // DNG linear raw (Apple ProRAW)
        private const int MaxSubIfds = 16;
        private const int MaxEntries = 1024;
        private const int EntryBytes = 4096; // enough for an IFD of up to 340 entries

        private sealed class SubIfdInfo
        {
            public int Width;
            public int Height;
            public int BitsPerSample;
            public int Photometric;
            public int NewSubfileType;
        }

        /// <summary>
        /// Returns the BitsPerSample of the raw sensor SubIFD (CFA / LinearRaw, or the largest
        /// full-resolution SubIFD when the photometric tag is neither), or null when the file is
        /// not a TIFF with SubIFDs.
        /// </summary>
        public static int? TryGetRawBitsPerSample(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;

                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                {
                    long length = stream.Length;
                    if (length < 16)
                        return null;

                    var header = new byte[16];
                    if (ReadAt(stream, 0, header, header.Length) < header.Length)
                        return null;

                    bool little;
                    if (header[0] == 0x49 && header[1] == 0x49)
                        little = true;
                    else if (header[0] == 0x4D && header[1] == 0x4D)
                        little = false;
                    else
                        return null;

                    int magic = little ? header[2] | (header[3] << 8) : (header[2] << 8) | header[3];
                    if (magic != 42)
                        return null; // not a plain TIFF (CR2 uses 42 too but has no SubIFDs; RAF/CRX excluded)

                    long ifd0 = ReadU32(header, 4, little);
                    if (ifd0 < 8 || ifd0 + 2 > length)
                        return null;

                    int[] subIfdOffsets = ReadSubIfdOffsets(stream, ifd0, length, little);
                    if (subIfdOffsets == null || subIfdOffsets.Length == 0)
                        return null;

                    SubIfdInfo bestRaw = null;
                    SubIfdInfo bestFull = null;
                    for (int i = 0; i < subIfdOffsets.Length && i < MaxSubIfds; i++)
                    {
                        var info = ReadSubIfd(stream, subIfdOffsets[i], length, little);
                        if (info == null || info.BitsPerSample <= 0 || info.BitsPerSample > 64)
                            continue;

                        long area = (long)info.Width * info.Height;
                        if (info.Photometric == PhotometricCfa || info.Photometric == PhotometricLinearRaw)
                        {
                            if (bestRaw == null || area > (long)bestRaw.Width * bestRaw.Height)
                                bestRaw = info;
                        }
                        else if (info.NewSubfileType == 0 && info.Width > 0 && info.Height > 0 && info.BitsPerSample >= 8)
                        {
                            if (bestFull == null || area > (long)bestFull.Width * bestFull.Height)
                                bestFull = info;
                        }
                    }

                    var chosen = bestRaw ?? bestFull;
                    if (chosen == null)
                        return null;
                    return chosen.BitsPerSample;
                }
            }
            catch
            {
                return null;
            }
        }

        private static int[] ReadSubIfdOffsets(FileStream stream, long ifdOffset, long length, bool little)
        {
            var buffer = new byte[EntryBytes];
            int read = ReadAt(stream, ifdOffset, buffer, buffer.Length);
            if (read < 2)
                return null;

            int count = ReadU16(buffer, 0, little);
            if (count <= 0 || count > MaxEntries)
                return null;

            for (int i = 0; i < count; i++)
            {
                int p = 2 + i * 12;
                if (p + 12 > read)
                    break;
                int tag = ReadU16(buffer, p, little);
                if (tag != TagSubIfds)
                    continue;

                int type = ReadU16(buffer, p + 2, little);
                uint valueCount = ReadU32(buffer, p + 4, little);
                int elementSize = type == 3 ? 2 : type == 4 || type == 13 ? 4 : 0;
                if (elementSize == 0 || valueCount == 0 || valueCount > MaxSubIfds)
                    return null;

                long total = (long)valueCount * elementSize;
                var raw = new byte[total];
                if (total <= 4)
                {
                    Array.Copy(buffer, p + 8, raw, 0, (int)total);
                }
                else
                {
                    long dataOffset = ReadU32(buffer, p + 8, little);
                    if (dataOffset + total > length || ReadAt(stream, dataOffset, raw, (int)total) != (int)total)
                        return null;
                }

                var offsets = new int[valueCount];
                for (int k = 0; k < valueCount; k++)
                {
                    offsets[k] = elementSize == 2
                        ? ReadU16(raw, k * 2, little)
                        : (int)Math.Min(int.MaxValue, ReadU32(raw, k * 4, little));
                }
                return offsets;
            }
            return null;
        }

        private static SubIfdInfo ReadSubIfd(FileStream stream, long ifdOffset, long length, bool little)
        {
            if (ifdOffset < 8 || ifdOffset + 2 > length)
                return null;

            var buffer = new byte[EntryBytes];
            int read = ReadAt(stream, ifdOffset, buffer, buffer.Length);
            if (read < 2)
                return null;

            int count = ReadU16(buffer, 0, little);
            if (count <= 0 || count > MaxEntries)
                return null;

            var info = new SubIfdInfo();
            for (int i = 0; i < count; i++)
            {
                int p = 2 + i * 12;
                if (p + 12 > read)
                    break;

                int tag = ReadU16(buffer, p, little);
                int type = ReadU16(buffer, p + 2, little);
                uint valueCount = ReadU32(buffer, p + 4, little);
                switch (tag)
                {
                    case TagImageWidth:
                        info.Width = (int)Math.Min(int.MaxValue, ReadScalar(buffer, p, type, little));
                        break;
                    case TagImageLength:
                        info.Height = (int)Math.Min(int.MaxValue, ReadScalar(buffer, p, type, little));
                        break;
                    case TagPhotometricInterpretation:
                        info.Photometric = (int)Math.Min(int.MaxValue, ReadScalar(buffer, p, type, little));
                        break;
                    case TagNewSubfileType:
                        info.NewSubfileType = (int)Math.Min(int.MaxValue, ReadScalar(buffer, p, type, little));
                        break;
                    case TagBitsPerSample:
                        // Count is SamplesPerPixel (1-4); the first sample's depth is enough here.
                        if (valueCount >= 1)
                        {
                            long total = (long)valueCount * (type == 3 ? 2 : 4);
                            if (total <= 4)
                            {
                                info.BitsPerSample = (int)ReadScalar(buffer, p, type, little);
                            }
                            else if (type == 3)
                            {
                                long dataOffset = ReadU32(buffer, p + 8, little);
                                var two = new byte[2];
                                if (dataOffset + 2 <= length && ReadAt(stream, dataOffset, two, 2) == 2)
                                    info.BitsPerSample = ReadU16(two, 0, little);
                            }
                        }
                        break;
                }
            }
            return info;
        }

        private static uint ReadScalar(byte[] entry, int p, int type, bool little)
        {
            switch (type)
            {
                case 1: // BYTE
                    return entry[p + 8];
                case 3: // SHORT
                    return (uint)ReadU16(entry, p + 8, little);
                case 4: // LONG
                default:
                    return ReadU32(entry, p + 8, little);
            }
        }

        private static int ReadAt(Stream stream, long offset, byte[] buffer, int count)
        {
            stream.Seek(offset, SeekOrigin.Begin);
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0)
                    break;
                total += read;
            }
            return total;
        }

        private static int ReadU16(byte[] data, int offset, bool little)
        {
            if (little)
                return data[offset] | (data[offset + 1] << 8);
            return (data[offset] << 8) | data[offset + 1];
        }

        private static uint ReadU32(byte[] data, int offset, bool little)
        {
            if (little)
                return (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));
            return (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);
        }
    }
}
