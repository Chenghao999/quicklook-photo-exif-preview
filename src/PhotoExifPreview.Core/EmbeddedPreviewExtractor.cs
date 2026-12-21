using System;
using System.Collections.Generic;
using System.IO;

namespace PhotoExifPreview.Core
{
    /// <summary>
    /// A JPEG preview embedded in a RAW file, extracted without any native image library.
    /// </summary>
    public sealed class EmbeddedJpeg
    {
        public byte[] Data { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public long Offset { get; set; }
        public int IfdIndex { get; set; }
        /// <summary>"JpgFromRaw", "PreviewImage", "TIFF JPEG", "RAF JPEG" or "CR3 PRVW"</summary>
        public string Origin { get; set; }
        /// <summary>Orientation tag (0x0112) from IFD0 of the RAW container, 1 when absent.</summary>
        public int RawOrientation { get; set; } = 1;

        public int Length => Data?.Length ?? 0;
    }

    /// <summary>
    /// Extracts the largest embedded JPEG preview from TIFF-based RAW files
    /// (Sony ARW, Canon CR2, Nikon NEF, DNG, Pentax PEF, ...) and Fujifilm RAF.
    ///
    /// This is the same strategy lumen-raw uses for cameras whose RAW compression LibRaw cannot
    /// decode (e.g. Sony "Compressed RAW 2" on the A7 V / ILCE-7M5): the camera's own full-size
    /// JPEG (JpgFromRaw) becomes the preview. It also works for the A7 V lossless-compressed
    /// ARW files that are too new for the bundled LibRaw 0.21.
    /// </summary>
    public static class EmbeddedPreviewExtractor
    {
        private const int ProbeBytes = 262144;       // 256 KB: enough to reach SOF in camera previews
        private const int MinLength = 2048;
        private const long MaxLength = 128L * 1024 * 1024;
        private const int MaxIfds = 16;
        private const int MaxEntriesPerIfd = 1024;
        private const int MaxArrayValues = 64;
        private const int CrxHeadBytes = 4 * 1024 * 1024; // CR3 previews precede the sensor data (mdat)

        private static readonly byte[] CrxPreviewType = { (byte)'P', (byte)'R', (byte)'V', (byte)'W' };

        private sealed class Candidate
        {
            public long Offset;
            public long Length;
            public int IfdIndex;
            public string Origin;
        }

        public static EmbeddedJpeg TryExtract(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;

                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long fileLength = stream.Length;
                    if (fileLength < 16)
                        return null;

                    var head = new byte[16];
                    ReadAt(stream, 0, head, head.Length);

                    if (IsTiffLike(head))
                        return ExtractFromTiff(stream, fileLength);
                    if (IsRaf(head))
                        return ExtractFromRaf(stream, fileLength);
                    if (IsCrx(head))
                        return ExtractFromCrx(stream, fileLength);
                    return null;
                }
            }
            catch
            {
                return null;
            }
        }

        private static bool IsTiffLike(byte[] h)
        {
            // "II" little endian: 42 (TIFF), 0x55 (Panasonic RW2), "RO"/"RS" (Olympus ORF)
            if (h[0] == 0x49 && h[1] == 0x49)
            {
                int magic = h[2] | (h[3] << 8);
                if (magic == 42 || magic == 0x55 || magic == 0x4F52 || magic == 0x5352 || magic == 0x2A00)
                    return true;
            }

            // "MM" big endian: 42 or "OR"
            if (h[0] == 0x4D && h[1] == 0x4D)
            {
                int magic = (h[2] << 8) | h[3];
                if (magic == 42 || magic == 0x4F52)
                    return true;
            }

            return false;
        }

        private static bool IsRaf(byte[] h)
        {
            return h[0] == 0x46 && h[1] == 0x55 && h[2] == 0x4A && h[3] == 0x49 &&
                   h[4] == 0x46 && h[5] == 0x49 && h[6] == 0x4C && h[7] == 0x4D;
        }

        private static bool IsCrx(byte[] h)
        {
            // ISO BMFF "ftyp" box with the Canon CRX brand: "....ftypcrx ".
            return h.Length >= 12 &&
                   h[4] == 0x66 && h[5] == 0x74 && h[6] == 0x79 && h[7] == 0x70 &&
                   h[8] == 0x63 && h[9] == 0x72 && h[10] == 0x78 && h[11] == 0x20;
        }

        /// <summary>
        /// Canon CR3 (CRX container): the full-size preview is a PRVW box inside the moov/uuid boxes
        /// before the sensor data. With a normal JPEG preview its payload starts with FF D8, e.g.
        /// 1620 x 1080 on an EOS R6 Mark III. HDR-PQ files carry HEVC (hvcC) in the same box instead;
        /// those are skipped here and decoded by Cr3HevcPreview.
        ///
        /// Box layout, with <c>p</c> at the 'P' of "PRVW":
        ///   [size u32][PRVW][version u32][u16][width u16][height u16][u16][length u32][payload]
        /// </summary>
        private static EmbeddedJpeg ExtractFromCrx(FileStream stream, long fileLength)
        {
            int readLength = (int)Math.Min(fileLength, CrxHeadBytes);
            var head = new byte[readLength];
            ReadAt(stream, 0, head, readLength);

            var candidates = new List<Candidate>();
            int position = 0;
            while (position + 24 <= readLength)
            {
                int p = IndexOf(head, position, readLength, CrxPreviewType);
                if (p < 0)
                    break;
                position = p + 1;
                if (p < 4 || p + 20 > readLength)
                    continue;

                int width = (head[p + 10] << 8) | head[p + 11];
                int height = (head[p + 12] << 8) | head[p + 13];
                long payloadLength = ((long)head[p + 16] << 24) | ((long)head[p + 17] << 16) |
                                     ((long)head[p + 18] << 8) | head[p + 19];
                if (width <= 0 || height <= 0 || payloadLength < MinLength || payloadLength > MaxLength)
                    continue;
                if (p + 20 + payloadLength > readLength)
                    continue;
                if (!JpegProbe.IsJpeg(head, p + 20, 3))
                    continue;

                candidates.Add(new Candidate
                {
                    Offset = p + 20,
                    Length = payloadLength,
                    IfdIndex = 0,
                    Origin = "CR3 PRVW",
                });
            }

            // CR3 has no TIFF Orientation tag in the box header; the pipeline applies the RAW
            // orientation (EXIF Orientation 8 = rotate 270 CW on a portrait R6 Mark III shot) itself.
            return PickBest(stream, fileLength, candidates, 1);
        }

        private static int IndexOf(byte[] data, int start, int end, byte[] pattern)
        {
            int last = end - pattern.Length;
            for (int i = start; i <= last; i++)
            {
                if (data[i] != pattern[0])
                    continue;
                int j = 1;
                while (j < pattern.Length && data[i + j] == pattern[j])
                    j++;
                if (j == pattern.Length)
                    return i;
            }
            return -1;
        }

        private static EmbeddedJpeg ExtractFromTiff(FileStream stream, long fileLength)
        {
            var head = new byte[8];
            ReadAt(stream, 0, head, 8);
            bool little = head[0] == 0x49;

            long ifdOffset = JpegProbe.ReadU32(head, 4, little);
            var candidates = new List<Candidate>();
            var visited = new HashSet<long>();
            var entry = new byte[12];
            var countBuffer = new byte[2];
            var nextBuffer = new byte[4];

            int rawOrientation = 1;
            int ifdIndex = 0;
            while (ifdOffset >= 8 && ifdOffset + 2 <= fileLength && ifdIndex < MaxIfds && visited.Add(ifdOffset))
            {
                ReadAt(stream, ifdOffset, countBuffer, 2);
                int count = JpegProbe.ReadU16(countBuffer, 0, little);
                if (count <= 0 || count > MaxEntriesPerIfd)
                    break;

                long entriesPos = ifdOffset + 2;
                if (entriesPos + count * 12L + 4 > fileLength)
                    break;

                uint jpegOffset = 0, jpegLength = 0;
                int compression = -1;
                byte[] stripOffsetsEntry = null;
                byte[] stripCountsEntry = null;

                for (int i = 0; i < count; i++)
                {
                    ReadAt(stream, entriesPos + i * 12L, entry, 12);
                    int tag = JpegProbe.ReadU16(entry, 0, little);
                    int type = JpegProbe.ReadU16(entry, 2, little);
                    uint valueCount = JpegProbe.ReadU32(entry, 4, little);

                    switch (tag)
                    {
                        case 0x0201: // JPEGInterchangeFormat
                            if (TryInlineScalar(entry, type, little, out uint jo))
                                jpegOffset = jo;
                            break;
                        case 0x0202: // JPEGInterchangeFormatLength
                            if (TryInlineScalar(entry, type, little, out uint jl))
                                jpegLength = jl;
                            break;
                        case 0x0103: // Compression
                            if (TryInlineScalar(entry, type, little, out uint comp))
                                compression = (int)comp;
                            break;
                        case 0x0111: // StripOffsets
                            stripOffsetsEntry = (byte[])entry.Clone();
                            break;
                        case 0x0117: // StripByteCounts
                            stripCountsEntry = (byte[])entry.Clone();
                            break;
                        case 0x0112: // Orientation (IFD0 only)
                            if (ifdIndex == 0 && TryInlineScalar(entry, type, little, out uint orientation) &&
                                orientation >= 1 && orientation <= 8)
                                rawOrientation = (int)orientation;
                            break;
                    }
                }

                if (jpegOffset > 0 && jpegLength > 0)
                {
                    candidates.Add(new Candidate
                    {
                        Offset = jpegOffset,
                        Length = jpegLength,
                        IfdIndex = ifdIndex,
                        Origin = ifdIndex == 0 ? "PreviewImage" : "JpgFromRaw",
                    });
                }
                else if ((compression == 6 || compression == 7) && stripOffsetsEntry != null && stripCountsEntry != null)
                {
                    // JPEG-in-TIFF strips (Canon CR2 stores its full-size JPEG preview this way).
                    if (TryReadLongArray(stream, stripOffsetsEntry, little, out uint[] offsets) &&
                        TryReadLongArray(stream, stripCountsEntry, little, out uint[] counts) &&
                        offsets.Length == counts.Length && offsets.Length > 0)
                    {
                        bool contiguous = true;
                        long total = 0;
                        for (int i = 0; i < offsets.Length; i++)
                        {
                            if (offsets[i] != offsets[0] + total)
                            {
                                contiguous = false;
                                break;
                            }
                            total += counts[i];
                        }

                        if (contiguous && total > 0)
                        {
                            candidates.Add(new Candidate
                            {
                                Offset = offsets[0],
                                Length = total,
                                IfdIndex = ifdIndex,
                                Origin = "TIFF JPEG",
                            });
                        }
                    }
                }

                ReadAt(stream, entriesPos + count * 12L, nextBuffer, 4);
                long next = JpegProbe.ReadU32(nextBuffer, 0, little);
                if (next <= ifdOffset)
                    break;
                ifdOffset = next;
                ifdIndex++;
            }

            return PickBest(stream, fileLength, candidates, rawOrientation);
        }

        private static EmbeddedJpeg ExtractFromRaf(FileStream stream, long fileLength)
        {
            // FUJIFILM RAF header: JPEG offset at byte 84, length at byte 88 (big endian).
            var header = new byte[92];
            ReadAt(stream, 0, header, header.Length);
            long offset = JpegProbe.ReadU32(header, 84, false);
            long length = JpegProbe.ReadU32(header, 88, false);
            var candidates = new List<Candidate>
            {
                new Candidate { Offset = offset, Length = length, IfdIndex = 0, Origin = "RAF JPEG" },
            };
            return PickBest(stream, fileLength, candidates, 1);
        }

        private static EmbeddedJpeg PickBest(FileStream stream, long fileLength, List<Candidate> candidates, int rawOrientation)
        {
            Candidate best = null;
            long bestArea = -1;
            int bestWidth = 0, bestHeight = 0;

            foreach (var candidate in candidates)
            {
                if (candidate.Offset < 8 || candidate.Length < MinLength || candidate.Length > MaxLength)
                    continue;
                if (candidate.Offset + candidate.Length > fileLength)
                    continue;

                int probeLength = (int)Math.Min(candidate.Length, ProbeBytes);
                var probe = new byte[probeLength];
                ReadAt(stream, candidate.Offset, probe, probeLength);
                if (!JpegProbe.IsJpeg(probe, 0, probeLength))
                    continue;
                if (!JpegProbe.TryGetSize(probe, out int width, out int height))
                    continue;

                long area = (long)width * height;
                if (area > bestArea)
                {
                    bestArea = area;
                    best = candidate;
                    bestWidth = width;
                    bestHeight = height;
                }
            }

            if (best == null)
                return null;

            var data = new byte[(int)best.Length];
            ReadAt(stream, best.Offset, data, data.Length);

            return new EmbeddedJpeg
            {
                Data = data,
                Width = bestWidth,
                Height = bestHeight,
                Offset = best.Offset,
                IfdIndex = best.IfdIndex,
                Origin = best.Origin,
                RawOrientation = rawOrientation,
            };
        }

        private static bool TryInlineScalar(byte[] entry, int type, bool little, out uint value)
        {
            value = 0;
            switch (type)
            {
                case 3: // SHORT
                    value = (uint)JpegProbe.ReadU16(entry, 8, little);
                    return true;
                case 4: // LONG
                    value = JpegProbe.ReadU32(entry, 8, little);
                    return true;
                case 1: // BYTE
                    value = entry[8];
                    return true;
                default:
                    return false;
            }
        }

        private static bool TryReadLongArray(FileStream stream, byte[] entry, bool little, out uint[] values)
        {
            values = null;
            int type = JpegProbe.ReadU16(entry, 2, little);
            uint count = JpegProbe.ReadU32(entry, 4, little);
            if (count == 0 || count > MaxArrayValues)
                return false;

            int size = type == 3 ? 2 : type == 4 ? 4 : type == 1 ? 1 : 0;
            if (size == 0)
                return false;

            int total = (int)count * size;
            var raw = new byte[total];
            if (total <= 4)
            {
                Array.Copy(entry, 8, raw, 0, total);
            }
            else
            {
                long offset = JpegProbe.ReadU32(entry, 8, little);
                if (offset + total > stream.Length)
                    return false;
                ReadAt(stream, offset, raw, total);
            }

            var result = new uint[count];
            for (int i = 0; i < count; i++)
            {
                int p = i * size;
                if (type == 3)
                    result[i] = (uint)JpegProbe.ReadU16(raw, p, little);
                else if (type == 4)
                    result[i] = JpegProbe.ReadU32(raw, p, little);
                else
                    result[i] = raw[p];
            }

            values = result;
            return true;
        }

        private static void ReadAt(Stream stream, long offset, byte[] buffer, int count)
        {
            stream.Seek(offset, SeekOrigin.Begin);
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0)
                    throw new EndOfStreamException("Unexpected end of file while reading embedded preview.");
                total += read;
            }
        }
    }
}
