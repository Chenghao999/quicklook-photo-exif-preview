using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace PhotoPro.Core
{
    /// <summary>
    /// Read-only parser for Photoshop documents (.psd, .psb). Reads the header, image resources
    /// (resolution, ICC profile, embedded thumbnail, XMP) and decodes the flattened composite image
    /// (raw, PackBits RLE or ZIP compression) to RGB24, downscaled to <see cref="MaxEdge"/> while
    /// decoding so very large documents stay cheap. Editing is never attempted.
    /// </summary>
    public sealed class PsdLayerInfo
    {
        public string Name { get; set; }
        public int Opacity { get; set; } = 255;
        public bool Hidden { get; set; }
    }

    public sealed class PsdReadResult
    {
        /// <summary>Layer names (top-most first, capped at 50) parsed from the layer records.</summary>
        public List<PsdLayerInfo> Layers { get; set; } = new List<PsdLayerInfo>();
        public int Width { get; set; }
        public int Height { get; set; }
        public int Depth { get; set; }
        public int ColorMode { get; set; }
        public int Channels { get; set; }
        public int? LayerCount { get; set; }
        public bool MergedAlpha { get; set; }
        public double? ResolutionX { get; set; }
        public double? ResolutionY { get; set; }
        public byte[] IccBytes { get; set; }
        public byte[] ThumbnailJpeg { get; set; }
        public int ThumbnailWidth { get; set; }
        public int ThumbnailHeight { get; set; }
        public string XmpText { get; set; }
        public byte[] RgbPixels { get; set; }
        public int PreviewWidth { get; set; }
        public int PreviewHeight { get; set; }
        public int PreviewScale { get; set; } = 1;
        public string Warning { get; set; }

        public bool HasComposite
        {
            get { return RgbPixels != null && PreviewWidth > 0 && PreviewHeight > 0; }
        }

        public string ColorModeName
        {
            get { return PsdReader.DescribeColorMode(ColorMode); }
        }
    }

    public static class PsdReader
    {
        public const int MaxEdge = 3840;
        private const int MaxResourceBytes = 64 * 1024 * 1024;
        private const long MaxRowBytes = 64L * 1024 * 1024;
        private const long MaxDeflatedBytes = 1024L * 1024 * 1024;

        public static bool IsPsd(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var sig = new byte[4];
                    return ReadFully(stream, sig, 4) == 4 && sig[0] == 0x38 && sig[1] == 0x42 && sig[2] == 0x50 && sig[3] == 0x53;
                }
            }
            catch
            {
                return false;
            }
        }

        public static PsdReadResult Read(string path, int maxEdge = MaxEdge)
        {
            if (maxEdge < 1)
                maxEdge = 1;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                return Read(stream, maxEdge);
            }
        }

        private static PsdReadResult Read(Stream stream, int maxEdge)
        {
            var result = new PsdReadResult();
            // --- header (26 bytes) ---
            var header = ReadExact(stream, 26, "PSD header");
            if (header == null)
                throw new InvalidDataException("Not a Photoshop document (header too short).");
            if (header[0] != '8' || header[1] != 'B' || header[2] != 'P' || header[3] != 'S')
                throw new InvalidDataException("Not a Photoshop document (missing 8BPS signature).");
            int version = (header[4] << 8) | header[5];
            if (version != 1 && version != 2)
                throw new InvalidDataException("Unsupported PSD version " + version + ".");
            bool psb = version == 2;
            result.Channels = (header[12] << 8) | header[13];
            long rows = ReadU32(header, 14);
            long cols = ReadU32(header, 18);
            result.Depth = (header[22] << 8) | header[23];
            result.ColorMode = (header[24] << 8) | header[25];
            if (cols <= 0 || rows <= 0 || cols > 300000 || rows > 300000)
                throw new InvalidDataException("Invalid PSD dimensions " + cols + " × " + rows + ".");
            result.Width = (int)cols;
            result.Height = (int)rows;

            // --- colour mode data (palette for indexed images) ---
            byte[] palette = null;
            long colorDataLength = ReadU32Exact(stream);
            if (result.ColorMode == 2 && colorDataLength >= 768)
            {
                palette = ReadExact(stream, 768, "PSD colour mode data");
                Skip(stream, colorDataLength - 768);
            }
            else
            {
                Skip(stream, colorDataLength);
            }

            // --- image resources ---
            long resourcesLength = ReadU32Exact(stream);
            long resourcesStart = stream.Position;
            long resourcesEnd = resourcesStart + resourcesLength;
            while (stream.Position + 12 <= resourcesEnd)
            {
                string signature = Encoding.ASCII.GetString(ReadExact(stream, 4, "PSD resource signature"));
                if (signature != "8BIM" && signature != "MeSa" && signature != "AgHg" && signature != "PHUT" && signature != "DCSR")
                    break;
                int id = ((stream.ReadByte() & 0xFF) << 8) | (stream.ReadByte() & 0xFF);
                int nameLength = stream.ReadByte();
                if (nameLength < 0)
                    break;
                // Pascal string padded to an even length: the length byte was already consumed,
                // so skip the name plus one pad byte when (1 + length) is odd.
                int nameTotal = nameLength + 1;
                Skip(stream, nameLength + (nameTotal & 1));
                long size = ReadU32Exact(stream);
                long dataStart = stream.Position;
                if (size < 0 || dataStart + size > stream.Length)
                    break;
                switch (id)
                {
                    case 1005: // ResolutionInfo
                        if (size >= 16 && size <= MaxResourceBytes)
                        {
                            var res = ReadExact(stream, 16, "PSD resolution");
                            double h = (res[0] * 16777216.0 + res[1] * 65536.0 + res[2] * 256.0 + res[3]) / 65536.0;
                            double v = (res[8] * 16777216.0 + res[9] * 65536.0 + res[10] * 256.0 + res[11]) / 65536.0;
                            if (h > 0) result.ResolutionX = h;
                            if (v > 0) result.ResolutionY = v;
                        }
                        break;
                    case 1039: // ICC profile
                        if (size > 0 && size <= MaxResourceBytes)
                            result.IccBytes = ReadExact(stream, (int)size, "PSD ICC profile");
                        break;
                    case 1036: // Thumbnail resource (format 1 = JPEG)
                        if (size >= 28 && size <= MaxResourceBytes)
                        {
                            var thumb = ReadExact(stream, (int)size, "PSD thumbnail");
                            long format = ReadU32(thumb, 0);
                            if (format == 1)
                            {
                                int tw = (int)Math.Min(int.MaxValue, ReadU32(thumb, 4));
                                int th = (int)Math.Min(int.MaxValue, ReadU32(thumb, 8));
                                long totalSize = ReadU32(thumb, 16);
                                long compressed = ReadU32(thumb, 20);
                                long jpegLength = compressed > 0 && 28 + compressed <= thumb.Length ? compressed : Math.Min(totalSize, thumb.Length) - 28;
                                if (jpegLength > 4 && 28 + jpegLength <= thumb.Length &&
                                    thumb[28] == 0xFF && thumb[29] == 0xD8)
                                {
                                    var jpeg = new byte[jpegLength];
                                    Buffer.BlockCopy(thumb, 28, jpeg, 0, (int)jpegLength);
                                    result.ThumbnailJpeg = jpeg;
                                    result.ThumbnailWidth = tw;
                                    result.ThumbnailHeight = th;
                                }
                            }
                        }
                        break;
                    case 1060: // XMP metadata
                        if (size > 0 && size <= 16 * 1024 * 1024)
                        {
                            var xmp = ReadExact(stream, (int)size, "PSD XMP");
                            result.XmpText = Encoding.UTF8.GetString(xmp);
                        }
                        break;
                }
                stream.Position = dataStart + size + (size & 1);
            }
            stream.Position = Math.Min(stream.Length, resourcesEnd);

            // --- layer and mask information (layer count and layer names) ---
            try
            {
                long layerMaskLength = psb ? ReadU64Exact(stream) : ReadU32Exact(stream);
                long layerMaskEnd = Math.Min(stream.Length, stream.Position + layerMaskLength);
                if (layerMaskLength > 0)
                {
                    long layerInfoLength = psb ? ReadU64Exact(stream) : ReadU32Exact(stream);
                    if (layerInfoLength > 0)
                    {
                        long infoStart = stream.Position;
                        long infoEnd = Math.Min(layerMaskEnd, infoStart + layerInfoLength);
                        int layerCount = (short)(((stream.ReadByte() & 0xFF) << 8) | (stream.ReadByte() & 0xFF));
                        result.LayerCount = Math.Abs(layerCount);
                        result.MergedAlpha = layerCount < 0;
                        try
                        {
                            ReadLayerRecords(stream, psb, Math.Abs(layerCount), infoEnd, result.Layers);
                        }
                        catch
                        {
                            // Layer names are optional metadata; keep the count and the composite.
                        }
                    }
                }
                stream.Position = layerMaskEnd;
            }
            catch
            {
                // Layer count is optional metadata; continue with the composite image if possible.
            }

            // --- image data (flattened composite) ---
            try
            {
                DecodeComposite(stream, psb, result, palette, maxEdge);
            }
            catch (Exception ex)
            {
                result.RgbPixels = null;
                result.Warning = ex.Message;
            }
            return result;
        }

        private const int MaxListedLayers = 50;

        /// <summary>
        /// Walks the layer records after the 2-byte layer count and collects each layer's name
        /// (the Unicode <c>luni</c> block wins over the legacy Pascal name), opacity and visibility.
        /// Group start/end divider records (<c>lsct</c> type 3, names starting with "&lt;/") are skipped.
        /// </summary>
        private static void ReadLayerRecords(Stream stream, bool psb, int layerCount, long infoEnd, List<PsdLayerInfo> layers)
        {
            for (int i = 0; i < layerCount && stream.Position + 18 <= infoEnd; i++)
            {
                Skip(stream, 16); // top, left, bottom, right
                int channelCount = ((stream.ReadByte() & 0xFF) << 8) | (stream.ReadByte() & 0xFF);
                if (channelCount < 0 || channelCount > 64)
                    break;
                Skip(stream, (long)channelCount * (psb ? 10 : 6)); // id (2) + data length (4 / 8)
                Skip(stream, 4); // blend mode signature
                Skip(stream, 4); // blend mode key
                int opacity = stream.ReadByte() & 0xFF;
                Skip(stream, 1); // clipping
                int flags = stream.ReadByte() & 0xFF;
                Skip(stream, 1); // filler
                long extraLength = ReadU32Exact(stream);
                long extraEnd = Math.Min(infoEnd, stream.Position + extraLength);
                if (extraEnd < stream.Position)
                    break;

                long maskLength = ReadU32Exact(stream);
                Skip(stream, maskLength);
                long blendingLength = ReadU32Exact(stream);
                Skip(stream, blendingLength);

                int nameLength = stream.ReadByte();
                if (nameLength < 0)
                    break;
                var nameBytes = ReadExact(stream, nameLength, "PSD layer name");
                string name = Encoding.GetEncoding(28591).GetString(nameBytes);
                int pascalTotal = 1 + nameLength;
                Skip(stream, (4 - (pascalTotal & 3)) & 3);

                bool divider = false;
                long pos = stream.Position;
                while (pos + 12 <= extraEnd)
                {
                    stream.Position = pos;
                    string signature = Encoding.ASCII.GetString(ReadExact(stream, 4, "PSD layer block signature"));
                    if (signature != "8BIM" && signature != "8B64")
                        break;
                    string key = Encoding.ASCII.GetString(ReadExact(stream, 4, "PSD layer block key"));
                    long length = ReadU32Exact(stream);
                    if (IsEightByteLengthKey(key))
                        length = (length << 32) | ReadU32Exact(stream);
                    long dataStart = stream.Position;
                    if (dataStart + length > extraEnd)
                        break;
                    if (key == "luni" && length >= 4)
                    {
                        var unicode = ReadExact(stream, (int)Math.Min(length, 4096), "PSD Unicode layer name");
                        int charCount = (int)ReadU32(unicode, 0);
                        int maxChars = Math.Min(charCount, (unicode.Length - 4) / 2);
                        var chars = new StringBuilder(maxChars);
                        for (int c = 0; c < maxChars; c++)
                        {
                            char ch = (char)((unicode[4 + c * 2] << 8) | unicode[5 + c * 2]);
                            if (ch != '\0')
                                chars.Append(ch);
                        }
                        if (chars.Length > 0)
                            name = chars.ToString();
                    }
                    else if (key == "lsct" && length >= 4)
                    {
                        var section = ReadExact(stream, 4, "PSD section divider");
                        long type = ReadU32(section, 0);
                        if (type == 3)
                            divider = true;
                    }
                    pos = dataStart + length;
                }
                stream.Position = extraEnd;

                if (!divider && !string.IsNullOrEmpty(name) && !name.StartsWith("</"))
                {
                    if (layers.Count < MaxListedLayers)
                    {
                        layers.Add(new PsdLayerInfo
                        {
                            Name = name.Trim(),
                            Opacity = (int)Math.Round(opacity * 100.0 / 255.0),
                            Hidden = (flags & 0x02) != 0,
                        });
                    }
                }
            }
        }

        private static bool IsEightByteLengthKey(string key)
        {
            switch (key)
            {
                case "LMsk":
                case "Lr16":
                case "Lr32":
                case "Layr":
                case "Mt16":
                case "Mt32":
                case "Mtrn":
                case "Alph":
                case "FMsk":
                case "lnk2":
                case "FEid":
                case "FXid":
                case "PxSD":
                    return true;
                default:
                    return false;
            }
        }

        private static void DecodeComposite(Stream stream, bool psb, PsdReadResult result, byte[] palette, int maxEdge)
        {
            int compression = ((stream.ReadByte() & 0xFF) << 8) | (stream.ReadByte() & 0xFF);
            if (compression < 0 || compression > 3)
                throw new InvalidDataException("Unsupported PSD compression " + compression + ".");

            int cols = result.Width;
            int rows = result.Height;
            int channels = result.Channels;
            int depth = result.Depth;
            int mode = result.ColorMode;

            bool bitmap = mode == 0 && depth == 1;
            bool indexed = mode == 2 && depth == 8 && palette != null;
            bool rgb = mode == 3;
            bool gray = mode == 1 || mode == 8;
            bool cmyk = mode == 4;
            bool lab = mode == 9;
            if (!bitmap && !rgb && !gray && !cmyk && !indexed && !lab)
                throw new InvalidDataException("Unsupported PSD colour mode " + DescribeColorMode(mode) + ".");
            if (!bitmap && depth != 8 && depth != 16 && depth != 32)
                throw new InvalidDataException("Unsupported PSD bit depth " + depth + ".");
            if (channels <= 0 || channels > 64)
                throw new InvalidDataException("Unsupported PSD channel count " + channels + ".");

            long rowBytes = bitmap ? (cols + 7L) / 8L : (long)cols * (depth / 8);
            if (rowBytes > MaxRowBytes)
                throw new InvalidDataException("PSD row is too wide to decode.");

            int scale = (int)Math.Max(1, Math.Max((cols + (long)maxEdge - 1) / maxEdge, (rows + (long)maxEdge - 1) / maxEdge));
            int targetW = (cols + scale - 1) / scale;
            int targetH = (rows + scale - 1) / scale;

            int neededChannels = rgb ? 3 : cmyk ? 4 : lab ? 3 : 1;
            int channelsToDecode = Math.Min(channels, Math.Max(neededChannels, 1));
            // RGB documents usually carry the composite alpha as the 4th channel; the 3 colour
            // channels are enough for the preview (the merged composite is matted on white).

            var planes = new byte[channelsToDecode][];
            for (int c = 0; c < channelsToDecode; c++)
                planes[c] = new byte[(long)targetW * targetH > int.MaxValue ? 0 : targetW * targetH];
            if (planes.Length > 0 && planes[0].Length == 0 && targetW * targetH > 0)
                throw new InvalidDataException("Decoded PSD preview would be too large.");

            var row = new byte[rowBytes];
            var floatScratch = new byte[4];

            if (compression == 1)
            {
                // RLE: one row-length entry per channel row (2 bytes PSD / 4 bytes PSB), then the rows.
                int entrySize = psb ? 4 : 2;
                long count = (long)channels * rows;
                if (count > 8_000_000L)
                    throw new InvalidDataException("PSD RLE table is too large.");
                var lengths = new long[count];
                var table = ReadExact(stream, (int)(count * entrySize), "PSD RLE table");
                for (long i = 0; i < count; i++)
                {
                    int o = (int)(i * entrySize);
                    lengths[i] = entrySize == 4 ? ReadU32(table, o) : ((table[o] << 8) | table[o + 1]);
                }

                long rowIndex = 0;
                for (int c = 0; c < channels; c++)
                {
                    byte[] plane = c < channelsToDecode ? planes[c] : null;
                    for (int y = 0; y < rows; y++, rowIndex++)
                    {
                        long length = lengths[rowIndex];
                        if (length < 0 || length > rowBytes * 2 + 1024)
                            throw new InvalidDataException("Invalid PSD RLE row length.");
                        var packed = ReadExact(stream, (int)length, "PSD RLE row");
                        DecodePackBits(packed, row, (int)rowBytes);
                        if (plane != null && y % scale == 0)
                            SampleRow(row, plane, (y / scale) * targetW, cols, scale, targetW, depth, bitmap, floatScratch);
                    }
                }
            }
            else if (compression == 0)
            {
                for (int c = 0; c < channels; c++)
                {
                    byte[] plane = c < channelsToDecode ? planes[c] : null;
                    for (int y = 0; y < rows; y++)
                    {
                        if (!ReadRow(stream, row, (int)rowBytes))
                            throw new InvalidDataException("PSD image data is truncated.");
                        if (plane != null && y % scale == 0)
                            SampleRow(row, plane, (y / scale) * targetW, cols, scale, targetW, depth, bitmap, floatScratch);
                    }
                }
            }
            else
            {
                // ZIP (2) / ZIP with prediction (3): one zlib stream for the whole image.
                int cmf = stream.ReadByte();
                int flg = stream.ReadByte();
                if (cmf < 0 || flg < 0)
                    throw new InvalidDataException("PSD image data is truncated.");
                using (var deflate = new DeflateStream(stream, CompressionMode.Decompress, true))
                {
                    long produced = 0;
                    bool predict = compression == 3;
                    for (int c = 0; c < channels; c++)
                    {
                        byte[] plane = c < channelsToDecode ? planes[c] : null;
                        for (int y = 0; y < rows; y++)
                        {
                            if (!ReadRow(deflate, row, (int)rowBytes))
                                throw new InvalidDataException("PSD ZIP image data is truncated.");
                            produced += rowBytes;
                            if (produced > MaxDeflatedBytes)
                                throw new InvalidDataException("PSD ZIP image data is too large.");
                            if (predict)
                                UndoPrediction(row, cols, depth);
                            if (plane != null && y % scale == 0)
                                SampleRow(row, plane, (y / scale) * targetW, cols, scale, targetW, depth, bitmap, floatScratch);
                        }
                    }
                }
            }

            // Compose RGB24 (top-down).
            var rgbPixels = new byte[targetW * targetH * 3];
            if (rgb)
            {
                byte[] r = planes[0], g = planes[1], b = planes[2];
                for (int i = 0, p = 0; i < r.Length; i++, p += 3)
                {
                    rgbPixels[p] = r[i];
                    rgbPixels[p + 1] = g[i];
                    rgbPixels[p + 2] = b[i];
                }
            }
            else if (cmyk)
            {
                byte[] cc = planes[0], mm = planes[1], yy = planes[2], kk = planes[3];
                for (int i = 0, p = 0; i < cc.Length; i++, p += 3)
                {
                    // PSD stores CMYK channels inverted: 255 = no ink, 0 = full ink.
                    int k = kk[i];
                    rgbPixels[p] = (byte)((cc[i] * k + 127) / 255);
                    rgbPixels[p + 1] = (byte)((mm[i] * k + 127) / 255);
                    rgbPixels[p + 2] = (byte)((yy[i] * k + 127) / 255);
                }
            }
            else if (lab)
            {
                byte[] l = planes[0], a = planes[1], b = planes[2];
                for (int i = 0, p = 0; i < l.Length; i++, p += 3)
                {
                    byte rr, gg, bb;
                    LabToSrgb(l[i], a[i], b[i], out rr, out gg, out bb);
                    rgbPixels[p] = rr;
                    rgbPixels[p + 1] = gg;
                    rgbPixels[p + 2] = bb;
                }
            }
            else if (indexed)
            {
                byte[] idx = planes[0];
                for (int i = 0, p = 0; i < idx.Length; i++, p += 3)
                {
                    int v = idx[i] * 3;
                    rgbPixels[p] = palette[v];
                    rgbPixels[p + 1] = palette[v + 1];
                    rgbPixels[p + 2] = palette[v + 2];
                }
            }
            else
            {
                byte[] g = planes[0];
                for (int i = 0, p = 0; i < g.Length; i++, p += 3)
                {
                    rgbPixels[p] = g[i];
                    rgbPixels[p + 1] = g[i];
                    rgbPixels[p + 2] = g[i];
                }
            }

            result.RgbPixels = rgbPixels;
            result.PreviewWidth = targetW;
            result.PreviewHeight = targetH;
            result.PreviewScale = scale;
        }

        /// <summary>
        /// Converts one 8-bit Photoshop Lab sample triple (L 0–255, a/b 0–255 with 128 = neutral)
        /// to sRGB: CIELAB (D50) → XYZ (D50) → Bradford-adapted XYZ (D65) → linear sRGB → gamma.
        /// </summary>
        internal static void LabToSrgb(byte l8, byte a8, byte b8, out byte r8, out byte g8, out byte b8Out)
        {
            double L = l8 * 100.0 / 255.0;
            double a = a8 - 128.0;
            double b = b8 - 128.0;
            double fy = (L + 16.0) / 116.0;
            double fx = fy + a / 500.0;
            double fz = fy - b / 200.0;
            double x = LabInverse(fx);
            double y = LabInverse(fy);
            double z = LabInverse(fz);
            // D50 reference white.
            double X = 0.9642 * x;
            double Y = 1.0000 * y;
            double Z = 0.8249 * z;
            // Bradford chromatic adaptation D50 → D65.
            double Xd = 0.9555766 * X - 0.0230393 * Y + 0.0631636 * Z;
            double Yd = -0.0282895 * X + 1.0099416 * Y + 0.0210077 * Z;
            double Zd = 0.0122982 * X - 0.0204830 * Y + 1.3299098 * Z;
            // XYZ (D65) → linear sRGB.
            double rl = 3.2404542 * Xd - 1.5371385 * Yd - 0.4985314 * Zd;
            double gl = -0.9692660 * Xd + 1.8760108 * Yd + 0.0415560 * Zd;
            double bl = 0.0556434 * Xd - 0.2040259 * Yd + 1.0572252 * Zd;
            r8 = GammaToByte(rl);
            g8 = GammaToByte(gl);
            b8Out = GammaToByte(bl);
        }

        private static double LabInverse(double t)
        {
            const double delta = 6.0 / 29.0;
            return t > delta ? t * t * t : 3.0 * delta * delta * (t - 4.0 / 29.0);
        }

        private static byte GammaToByte(double linear)
        {
            double v = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1.0 / 2.4) - 0.055;
            int value = (int)Math.Round(v * 255.0);
            return (byte)Math.Max(0, Math.Min(255, value));
        }

        private static void SampleRow(byte[] row, byte[] plane, int planeOffset, int cols, int scale, int targetW,
            int depth, bool bitmap, byte[] floatScratch)
        {
            if (bitmap)
            {
                // Photoshop bitmap mode stores inked pixels as set bits (1 = black, 0 = white).
                for (int x = 0; x < targetW; x++)
                {
                    int sx = Math.Min(cols - 1, x * scale);
                    int bit = (row[sx >> 3] >> (7 - (sx & 7))) & 1;
                    plane[planeOffset + x] = bit != 0 ? (byte)0 : (byte)255;
                }
                return;
            }
            if (depth == 8)
            {
                for (int x = 0; x < targetW; x++)
                    plane[planeOffset + x] = row[Math.Min(cols - 1, x * scale)];
                return;
            }
            if (depth == 16)
            {
                for (int x = 0; x < targetW; x++)
                {
                    int sx = Math.Min(cols - 1, x * scale);
                    plane[planeOffset + x] = row[sx * 2];
                }
                return;
            }
            // 32-bit float samples (big-endian IEEE 754), 0.0–1.0 maps to 0–255.
            for (int x = 0; x < targetW; x++)
            {
                int sx = Math.Min(cols - 1, x * scale) * 4;
                if (sx + 4 > row.Length)
                {
                    plane[planeOffset + x] = 0;
                    continue;
                }
                floatScratch[0] = row[sx + 3];
                floatScratch[1] = row[sx + 2];
                floatScratch[2] = row[sx + 1];
                floatScratch[3] = row[sx];
                float f = BitConverter.ToSingle(floatScratch, 0);
                if (float.IsNaN(f)) f = 0;
                int v = (int)Math.Round(f * 255f);
                plane[planeOffset + x] = (byte)Math.Max(0, Math.Min(255, v));
            }
        }

        private static void UndoPrediction(byte[] row, int cols, int depth)
        {
            if (depth == 8)
            {
                for (int i = 1; i < row.Length; i++)
                    row[i] = (byte)(row[i] + row[i - 1]);
                return;
            }
            if (depth == 16)
            {
                int prev = 0;
                for (int i = 0; i + 1 < cols * 2; i += 2)
                {
                    int v = (((row[i] & 0xFF) << 8) | (row[i + 1] & 0xFF)) + prev;
                    v &= 0xFFFF;
                    row[i] = (byte)(v >> 8);
                    row[i + 1] = (byte)v;
                    prev = v;
                }
                return;
            }
            if (depth == 32)
            {
                // 32-bit prediction keeps each row as four byte planes (byte 0 of every
                // sample, then byte 1, ...) with the byte delta running across the row.
                for (int i = 1; i < row.Length; i++)
                    row[i] = (byte)(row[i] + row[i - 1]);
                // Re-interleave the planes back to big-endian 4-byte samples for SampleRow.
                var planes = new byte[row.Length];
                Buffer.BlockCopy(row, 0, planes, 0, row.Length);
                for (int x = 0; x < cols; x++)
                {
                    row[x * 4] = planes[x];
                    row[x * 4 + 1] = planes[cols + x];
                    row[x * 4 + 2] = planes[cols * 2 + x];
                    row[x * 4 + 3] = planes[cols * 3 + x];
                }
            }
        }

        private static void DecodePackBits(byte[] packed, byte[] row, int rowBytes)
        {
            int src = 0;
            int dst = 0;
            int n = packed.Length;
            while (dst < rowBytes && src < n)
            {
                sbyte control = (sbyte)packed[src++];
                if (control >= 0)
                {
                    int count = control + 1;
                    if (src + count > n) count = n - src;
                    if (dst + count > rowBytes) count = rowBytes - dst;
                    Buffer.BlockCopy(packed, src, row, dst, count);
                    src += count;
                    dst += count;
                }
                else if (control != -128)
                {
                    int count = 1 - control;
                    if (src >= n) break;
                    byte value = packed[src++];
                    if (dst + count > rowBytes) count = rowBytes - dst;
                    for (int i = 0; i < count; i++)
                        row[dst++] = value;
                }
            }
            if (dst < rowBytes)
                throw new InvalidDataException("PSD RLE row decoded short.");
        }

        public static string DescribeColorMode(int mode)
        {
            switch (mode)
            {
                case 0: return "Bitmap";
                case 1: return "Grayscale";
                case 2: return "Indexed";
                case 3: return "RGB";
                case 4: return "CMYK";
                case 7: return "Multichannel";
                case 8: return "Duotone";
                case 9: return "Lab";
                default: return "Mode " + mode;
            }
        }

        // --- primitive helpers ---------------------------------------------------------

        private static long ReadU32(byte[] buffer, int offset)
        {
            return ((long)buffer[offset] << 24) | ((long)buffer[offset + 1] << 16) | ((long)buffer[offset + 2] << 8) | buffer[offset + 3];
        }

        private static int ReadFully(Stream stream, byte[] buffer, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = stream.Read(buffer, total, count - total);
                if (n <= 0)
                    break;
                total += n;
            }
            return total;
        }

        private static bool ReadRow(Stream stream, byte[] row, int count)
        {
            return ReadFully(stream, row, count) == count;
        }

        private static byte[] ReadExact(Stream stream, int count, string what)
        {
            var buffer = new byte[count];
            if (ReadFully(stream, buffer, count) != count)
                throw new InvalidDataException("Unexpected end of file while reading " + what + ".");
            return buffer;
        }

        private static long ReadU32Exact(Stream stream)
        {
            var b = ReadExact(stream, 4, "PSD section length");
            return ReadU32(b, 0);
        }

        private static long ReadU64Exact(Stream stream)
        {
            var b = ReadExact(stream, 8, "PSB section length");
            long value = ReadU32(b, 0);
            value = (value << 32) | ReadU32(b, 4);
            return value;
        }

        private static void Skip(Stream stream, long count)
        {
            if (count <= 0)
                return;
            if (stream.CanSeek)
            {
                stream.Seek(count, SeekOrigin.Current);
                return;
            }
            var buffer = new byte[8192];
            while (count > 0)
            {
                int n = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, count));
                if (n <= 0)
                    break;
                count -= n;
            }
        }
    }
}
