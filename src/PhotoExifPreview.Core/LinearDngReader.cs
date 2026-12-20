using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace PhotoExifPreview.Core
{
    public sealed class LinearDngResult
    {
        /// <summary>RGB24 (top-down), downscaled so the long edge is at most the requested limit.</summary>
        public byte[] RgbPixels { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int SourceWidth { get; set; }
        public int SourceHeight { get; set; }
        public bool Downscaled { get; set; }
        public bool ConvertedPrimaries { get; set; }
        public string Model { get; set; }
    }

    /// <summary>
    /// Decodes uncompressed 16-bit linear RGB DNG files (PhotometricInterpretation = LinearRaw 34892
    /// or RGB 2, 3 samples per pixel) without any external image library. These are files such as
    /// LUMEN RAW's exported linear DNGs (lumen-raw reads them with tifffile in dng.py) and other
    /// linear DNG exports; camera mosaic DNGs are handled by the embedded JPEG / LibRaw layers.
    ///
    /// The linear values are converted to display sRGB with the standard sRGB transfer curve, and
    /// when the file carries a non-sRGB ColorMatrix1 (Display P3, Adobe RGB, ...) the primaries are
    /// converted to sRGB first — the same maths as lumen-raw's dng.py / to_srgb_primaries.
    /// </summary>
    public static class LinearDngReader
    {
        private const ushort TagImageWidth = 256;
        private const ushort TagImageLength = 257;
        private const ushort TagBitsPerSample = 258;
        private const ushort TagCompression = 259;
        private const ushort TagPhotometric = 262;
        private const ushort TagStripOffsets = 273;
        private const ushort TagSamplesPerPixel = 277;
        private const ushort TagRowsPerStrip = 278;
        private const ushort TagStripByteCounts = 279;
        private const ushort TagPlanarConfiguration = 284;
        private const ushort TagPredictor = 317;
        private const ushort TagSampleFormat = 339;
        private const ushort TagUniqueCameraModel = 50708;
        private const ushort TagColorMatrix1 = 50721;

        private const int PhotometricRgb = 2;
        private const int PhotometricLinearRaw = 34892;

        private static readonly byte[] GammaLut = BuildGammaLut();

        private static readonly double[,] SrgbToXyz =
        {
            { 0.412453, 0.357580, 0.180423 },
            { 0.212671, 0.715160, 0.072169 },
            { 0.019334, 0.119193, 0.950227 },
        };

        private sealed class TiffEntry
        {
            public ushort Tag;
            public ushort Type;
            public uint Count;
            public byte[] Inline;   // the 4 value bytes from the entry
            public long DataOffset; // only meaningful when the value does not fit inline
        }

        public static LinearDngResult TryRead(string path, out string error)
        {
            return TryRead(path, 3840, out error);
        }

        public static LinearDngResult TryRead(string path, int maxOutputEdge, out string error)
        {
            error = null;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;

                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long fileLength = stream.Length;
                    if (fileLength < 16)
                        return null;

                    var header = new byte[8];
                    ReadAt(stream, 0, header, 8);

                    bool little;
                    if (header[0] == 0x49 && header[1] == 0x49)
                        little = true;
                    else if (header[0] == 0x4D && header[1] == 0x4D)
                        little = false;
                    else
                        return null;

                    if (U16(header, 2, little) != 42)
                        return null;

                    long ifdOffset = U32(header, 4, little);
                    if (ifdOffset < 8 || ifdOffset + 2 > fileLength)
                        return null;

                    var entries = ReadIfd(stream, ifdOffset, little, fileLength);
                    if (entries == null)
                        return null;

                    int width = GetInt(stream, entries, TagImageWidth, little, fileLength, 0);
                    int height = GetInt(stream, entries, TagImageLength, little, fileLength, 0);
                    if (width <= 0 || height <= 0 || width > 100000 || height > 100000)
                        return null;

                    int compression = GetInt(stream, entries, TagCompression, little, fileLength, 1);
                    if (compression != 1)
                        return null;

                    int photometric = GetInt(stream, entries, TagPhotometric, little, fileLength, -1);
                    if (photometric != PhotometricLinearRaw && photometric != PhotometricRgb)
                        return null;

                    int samples = GetInt(stream, entries, TagSamplesPerPixel, little, fileLength, 1);
                    if (samples != 3)
                        return null;

                    var bits = GetUIntArray(stream, entries, TagBitsPerSample, little, fileLength);
                    ushort[] bitDepth = bits != null ? ToUShorts(bits) : new ushort[] { 16, 16, 16 };
                    if (bitDepth.Length == 0)
                        return null;
                    for (int c = 0; c < samples; c++)
                    {
                        ushort b = bitDepth[Math.Min(c, bitDepth.Length - 1)];
                        if (b != 16)
                            return null;
                    }

                    int planar = GetInt(stream, entries, TagPlanarConfiguration, little, fileLength, 1);
                    if (planar != 1)
                        return null;

                    int predictor = GetInt(stream, entries, TagPredictor, little, fileLength, 1);
                    if (predictor != 1 && predictor != 2)
                        return null;

                    int sampleFormat = GetInt(stream, entries, TagSampleFormat, little, fileLength, 1);
                    if (sampleFormat != 1)
                        return null;

                    int rowsPerStrip = GetInt(stream, entries, TagRowsPerStrip, little, fileLength, height);
                    if (rowsPerStrip <= 0)
                        rowsPerStrip = height;

                    var stripOffsets = GetUIntArray(stream, entries, TagStripOffsets, little, fileLength);
                    var stripCounts = GetUIntArray(stream, entries, TagStripByteCounts, little, fileLength);
                    if (stripOffsets == null || stripCounts == null || stripOffsets.Length == 0 ||
                        stripOffsets.Length != stripCounts.Length)
                        return null;

                    int expectedStrips = (height + rowsPerStrip - 1) / rowsPerStrip;
                    if (stripOffsets.Length < expectedStrips)
                        return null;

                    // 16-bit values: linear -> display sRGB transfer curve lookup table.
                    double[,] conversion = null;
                    var colorMatrix = GetRationalArray(stream, entries, TagColorMatrix1, little, fileLength);
                    if (colorMatrix != null && colorMatrix.Length == 9)
                        conversion = ComputePrimariesConversion(colorMatrix);

                    string model = GetAscii(stream, entries, TagUniqueCameraModel, little, fileLength);

                    int scaleLongEdge = Math.Max(1, maxOutputEdge);
                    bool downscale = Math.Max(width, height) > scaleLongEdge;
                    int outWidth = width;
                    int outHeight = height;
                    if (downscale)
                    {
                        double scale = scaleLongEdge / (double)Math.Max(width, height);
                        outWidth = Math.Max(1, (int)Math.Round(width * scale));
                        outHeight = Math.Max(1, (int)Math.Round(height * scale));
                    }

                    var rgb = new byte[outWidth * outHeight * 3];
                    int rowBytes = width * 6;

                    // Large linear DNGs are decoded in parallel: each worker owns a contiguous range
                    // of output rows, its own FileStream and strip cache, and writes to disjoint rows.
                    int partitions = Math.Min(Environment.ProcessorCount, Math.Max(1, outHeight / 64));
                    if (partitions <= 1 || (long)outWidth * outHeight < 200000)
                    {
                        DecodeRowRange(stream, 0, outHeight, little, width, height, outHeight, rowBytes, rowsPerStrip,
                            predictor, stripOffsets, stripCounts, fileLength, outWidth, conversion, rgb);
                    }
                    else
                    {
                        Parallel.For(0, partitions, part =>
                        {
                            int y0 = outHeight * part / partitions;
                            int y1 = outHeight * (part + 1) / partitions;
                            using (var local = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                            {
                                DecodeRowRange(local, y0, y1, little, width, height, outHeight, rowBytes, rowsPerStrip,
                                    predictor, stripOffsets, stripCounts, fileLength, outWidth, conversion, rgb);
                            }
                        });
                    }

                    return new LinearDngResult
                    {
                        RgbPixels = rgb,
                        Width = outWidth,
                        Height = outHeight,
                        SourceWidth = width,
                        SourceHeight = height,
                        Downscaled = downscale,
                        ConvertedPrimaries = conversion != null,
                        Model = model,
                    };
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        /// <summary>
        /// Decodes output rows [startRow, endRow) into <paramref name="rgb"/> using the given stream.
        /// Thread-safe as long as each caller passes its own stream, strip cache and disjoint rows.
        /// </summary>
        private static void DecodeRowRange(Stream stream, int startRow, int endRow, bool little,
            int width, int height, int outHeight, int rowBytes, int rowsPerStrip, int predictor,
            uint[] stripOffsets, uint[] stripCounts, long fileLength, int outWidth,
            double[,] conversion, byte[] rgb)
        {
            int cachedStrip = -1;
            byte[] stripData = null;
            int cachedStripRows = 0;

            for (int oy = startRow; oy < endRow; oy++)
            {
                int sy = (int)((long)oy * height / outHeight);
                int stripIndex = sy / rowsPerStrip;
                if (stripIndex >= stripOffsets.Length)
                    throw new InvalidDataException("Linear DNG strip index out of range.");

                if (stripIndex != cachedStrip)
                {
                    long offset = stripOffsets[stripIndex];
                    long length = stripCounts[stripIndex];
                    if (offset < 0 || length <= 0 || length > 512L * 1024 * 1024 || offset + length > fileLength)
                        throw new InvalidDataException("Linear DNG strip data is outside the file.");

                    int firstRow = stripIndex * rowsPerStrip;
                    int rowsInStrip = Math.Min(rowsPerStrip, height - firstRow);
                    long needed = (long)rowsInStrip * rowBytes;
                    if (length < needed)
                        throw new InvalidDataException("Linear DNG strip data is too short.");

                    if (stripData == null || stripData.Length < needed)
                        stripData = new byte[needed];
                    ReadAt(stream, offset, stripData, (int)needed);

                    if (predictor == 2)
                    {
                        // TIFF horizontal differencing: each 16-bit sample adds the previous
                        // sample of the same row (mod 65536).
                        for (int r = 0; r < rowsInStrip; r++)
                        {
                            int predictorRowStart = r * rowBytes;
                            int previous = 0;
                            for (int i = predictorRowStart; i < predictorRowStart + rowBytes; i += 2)
                            {
                                int value = (U16(stripData, i, little) + previous) & 0xFFFF;
                                stripData[i] = (byte)value;
                                stripData[i + 1] = (byte)(value >> 8);
                                previous = value;
                            }
                        }
                    }

                    cachedStrip = stripIndex;
                    cachedStripRows = rowsInStrip;
                }

                int localRow = sy - stripIndex * rowsPerStrip;
                if (localRow < 0 || localRow >= cachedStripRows)
                    throw new InvalidDataException("Linear DNG strip row out of range.");
                int sourceRowStart = localRow * rowBytes;
                int outStart = oy * outWidth * 3;

                for (int ox = 0; ox < outWidth; ox++)
                {
                    int sx = (int)((long)ox * width / outWidth);
                    int p = sourceRowStart + sx * 6;
                    ushort r16 = (ushort)U16(stripData, p, little);
                    ushort g16 = (ushort)U16(stripData, p + 2, little);
                    ushort b16 = (ushort)U16(stripData, p + 4, little);

                    int o = outStart + ox * 3;
                    if (conversion == null)
                    {
                        rgb[o] = GammaLut[r16];
                        rgb[o + 1] = GammaLut[g16];
                        rgb[o + 2] = GammaLut[b16];
                    }
                    else
                    {
                        double r = r16 / 65535.0;
                        double g = g16 / 65535.0;
                        double b = b16 / 65535.0;
                        rgb[o] = GammaLut[ToLinearIndex(conversion[0, 0] * r + conversion[0, 1] * g + conversion[0, 2] * b)];
                        rgb[o + 1] = GammaLut[ToLinearIndex(conversion[1, 0] * r + conversion[1, 1] * g + conversion[1, 2] * b)];
                        rgb[o + 2] = GammaLut[ToLinearIndex(conversion[2, 0] * r + conversion[2, 1] * g + conversion[2, 2] * b)];
                    }
                }
            }
        }

        // ------------------------------------------------------------------------------------
        // TIFF helpers
        // ------------------------------------------------------------------------------------

        private static List<TiffEntry> ReadIfd(Stream stream, long ifdOffset, bool little, long fileLength)
        {
            if (ifdOffset + 2 > fileLength)
                return null;
            var countBytes = new byte[2];
            ReadAt(stream, ifdOffset, countBytes, 2);
            int count = U16(countBytes, 0, little);
            if (count <= 0 || count > 1024)
                return null;
            if (ifdOffset + 2 + count * 12L > fileLength)
                return null;

            var raw = new byte[count * 12];
            ReadAt(stream, ifdOffset + 2, raw, raw.Length);

            var list = new List<TiffEntry>(count);
            for (int i = 0; i < count; i++)
            {
                int p = i * 12;
                var entry = new TiffEntry
                {
                    Tag = (ushort)U16(raw, p, little),
                    Type = (ushort)U16(raw, p + 2, little),
                    Count = U32(raw, p + 4, little),
                    Inline = new byte[4],
                    DataOffset = U32(raw, p + 8, little),
                };
                Array.Copy(raw, p + 8, entry.Inline, 0, 4);
                list.Add(entry);
            }
            return list;
        }

        private static TiffEntry Find(List<TiffEntry> entries, ushort tag)
        {
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Tag == tag)
                    return entries[i];
            return null;
        }

        private static int TypeSize(ushort type)
        {
            switch (type)
            {
                case 1: case 2: case 6: case 7: return 1;
                case 3: case 8: return 2;
                case 4: case 9: case 11: return 4;
                case 5: case 10: case 12: return 8;
                default: return 0;
            }
        }

        private static byte[] ReadValues(Stream stream, TiffEntry entry, bool little, long fileLength)
        {
            int size = TypeSize(entry.Type);
            if (size == 0 || entry.Count == 0 || entry.Count > 1000000)
                return null;
            long total = (long)size * entry.Count;
            if (total <= 4)
            {
                var inline = new byte[total];
                Array.Copy(entry.Inline, inline, (int)total);
                return inline;
            }
            if (entry.DataOffset < 0 || entry.DataOffset + total > fileLength)
                return null;
            var data = new byte[total];
            ReadAt(stream, entry.DataOffset, data, data.Length);
            return data;
        }

        private static uint? GetScalar(Stream stream, List<TiffEntry> entries, ushort tag, bool little, long fileLength)
        {
            var entry = Find(entries, tag);
            if (entry == null)
                return null;
            var data = ReadValues(stream, entry, little, fileLength);
            if (data == null)
                return null;
            switch (entry.Type)
            {
                case 1: case 6: case 7: return data[0];
                case 3: case 8: return data.Length >= 2 ? (uint)U16(data, 0, little) : (uint?)null;
                case 4: case 9: return data.Length >= 4 ? U32(data, 0, little) : (uint?)null;
                default: return null;
            }
        }

        private static int GetInt(Stream stream, List<TiffEntry> entries, ushort tag, bool little, long fileLength, int fallback)
        {
            var value = GetScalar(stream, entries, tag, little, fileLength);
            return value.HasValue ? (int)value.Value : fallback;
        }

        private static uint[] GetUIntArray(Stream stream, List<TiffEntry> entries, ushort tag, bool little, long fileLength)
        {
            var entry = Find(entries, tag);
            if (entry == null)
                return null;
            var data = ReadValues(stream, entry, little, fileLength);
            if (data == null)
                return null;
            int size = TypeSize(entry.Type);
            if (size == 0 || data.Length < entry.Count * size)
                return null;

            var values = new uint[entry.Count];
            for (int i = 0; i < entry.Count; i++)
            {
                int p = i * size;
                switch (entry.Type)
                {
                    case 1: case 7: values[i] = data[p]; break;
                    case 3: values[i] = (uint)U16(data, p, little); break;
                    case 4: values[i] = U32(data, p, little); break;
                    default: return null;
                }
            }
            return values;
        }

        private static ushort[] ToUShorts(uint[] values)
        {
            var result = new ushort[values.Length];
            for (int i = 0; i < values.Length; i++)
                result[i] = (ushort)Math.Min(values[i], ushort.MaxValue);
            return result;
        }

        private static double[] GetRationalArray(Stream stream, List<TiffEntry> entries, ushort tag, bool little, long fileLength)
        {
            var entry = Find(entries, tag);
            if (entry == null || (entry.Type != 5 && entry.Type != 10))
                return null;
            var data = ReadValues(stream, entry, little, fileLength);
            if (data == null || data.Length < entry.Count * 8)
                return null;

            var values = new double[entry.Count];
            for (int i = 0; i < entry.Count; i++)
            {
                int p = i * 8;
                uint numerator = U32(data, p, little);
                uint denominator = U32(data, p + 4, little);
                if (entry.Type == 10)
                {
                    double num = unchecked((int)numerator);
                    double den = unchecked((int)denominator);
                    values[i] = den == 0 ? 0 : num / den;
                }
                else
                {
                    values[i] = denominator == 0 ? 0 : numerator / (double)denominator;
                }
            }
            return values;
        }

        private static string GetAscii(Stream stream, List<TiffEntry> entries, ushort tag, bool little, long fileLength)
        {
            var entry = Find(entries, tag);
            if (entry == null || entry.Type != 2)
                return null;
            var data = ReadValues(stream, entry, little, fileLength);
            if (data == null)
                return null;
            int length = data.Length;
            while (length > 0 && data[length - 1] == 0)
                length--;
            return Encoding.UTF8.GetString(data, 0, length).Trim();
        }

        private static void ReadAt(Stream stream, long offset, byte[] buffer, int count)
        {
            stream.Seek(offset, SeekOrigin.Begin);
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0)
                    throw new EndOfStreamException("Unexpected end of file.");
                total += read;
            }
        }

        private static int U16(byte[] data, int offset, bool little)
        {
            if (little)
                return data[offset] | (data[offset + 1] << 8);
            return (data[offset] << 8) | data[offset + 1];
        }

        private static uint U32(byte[] data, int offset, bool little)
        {
            if (little)
                return (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));
            return (uint)((data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3]);
        }

        // ------------------------------------------------------------------------------------
        // colour
        // ------------------------------------------------------------------------------------

        private static byte[] BuildGammaLut()
        {
            var lut = new byte[65536];
            for (int i = 0; i < 65536; i++)
            {
                double linear = i / 65535.0;
                double srgb = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1.0 / 2.4) - 0.055;
                if (srgb < 0) srgb = 0;
                if (srgb > 1) srgb = 1;
                lut[i] = (byte)Math.Round(srgb * 255.0);
            }
            return lut;
        }

        private static int ToLinearIndex(double linear)
        {
            if (linear <= 0) return 0;
            if (linear >= 1) return 65535;
            return (int)Math.Round(linear * 65535.0);
        }

        /// <summary>
        /// Mirrors lumen-raw's to_srgb_primaries: a DNG written in another output colour space
        /// stores that space's primaries in ColorMatrix1 (XYZ -> linear RGB). Returns the 3x3
        /// matrix that converts the file's linear RGB into linear sRGB, or null when the file is
        /// already sRGB.
        /// </summary>
        private static double[,] ComputePrimariesConversion(double[] colorMatrix1)
        {
            // ColorMatrix1 is SRATIONAL[9] (nine XYZ -> linear RGB values, row major).
            var xyzToRgb = new double[3, 3];
            for (int i = 0; i < 9; i++)
                xyzToRgb[i / 3, i % 3] = colorMatrix1[i];

            var xyzToRgbInverse = Invert3x3(xyzToRgb);
            var srgbToXyzInverse = Invert3x3(SrgbToXyz);
            if (xyzToRgbInverse == null || srgbToXyzInverse == null)
                return null;

            var conversion = Multiply3x3(srgbToXyzInverse, xyzToRgbInverse);
            double maxDifference = 0;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    double expected = r == c ? 1.0 : 0.0;
                    double diff = Math.Abs(conversion[r, c] - expected);
                    if (diff > maxDifference)
                        maxDifference = diff;
                }

            return maxDifference < 2e-3 ? null : conversion;
        }

        private static double[,] Invert3x3(double[,] m)
        {
            double a = m[0, 0], b = m[0, 1], c = m[0, 2];
            double d = m[1, 0], e = m[1, 1], f = m[1, 2];
            double g = m[2, 0], h = m[2, 1], i = m[2, 2];

            double det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
            if (Math.Abs(det) < 1e-12)
                return null;

            double invDet = 1.0 / det;
            return new[,]
            {
                { (e * i - f * h) * invDet, (c * h - b * i) * invDet, (b * f - c * e) * invDet },
                { (f * g - d * i) * invDet, (a * i - c * g) * invDet, (c * d - a * f) * invDet },
                { (d * h - e * g) * invDet, (b * g - a * h) * invDet, (a * e - b * d) * invDet },
            };
        }

        private static double[,] Multiply3x3(double[,] a, double[,] b)
        {
            var result = new double[3, 3];
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    result[r, c] = a[r, 0] * b[0, c] + a[r, 1] * b[1, c] + a[r, 2] * b[2, c];
            return result;
        }
    }
}
