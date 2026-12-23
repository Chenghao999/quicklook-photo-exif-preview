using System.Buffers.Binary;
using System.Text;

namespace PhotoExifPreview.Tests;

/// <summary>
/// Builders for small synthetic TIFF/RAW files so the embedded-preview logic can be tested
/// without shipping any real camera files.
/// </summary>
internal static class TestFixtures
{
    public const ushort TypeShort = 3;
    public const ushort TypeLong = 4;
    public const ushort TypeAscii = 2;
    public const ushort TypeRational = 5;

    public static string FixturePath(string name)
    {
        return Path.Combine(AppContext.BaseDirectory, "fixtures", name);
    }

    public static byte[] FixtureBytes(string name)
    {
        return File.ReadAllBytes(FixturePath(name));
    }

    public sealed class Entry
    {
        public ushort Tag;
        public ushort Type;
        public uint Value;

        public Entry(ushort tag, ushort type, uint value)
        {
            Tag = tag;
            Type = type;
            Value = value;
        }
    }

    /// <summary>
    /// Builds a minimal little-endian TIFF (or big-endian when <paramref name="littleEndian"/> is false)
    /// with the given IFD chain. Each IFD is a list of scalar entries; data blobs are appended after
    /// the last IFD and referenced through <paramref name="dataOffset"/> by the caller:
    /// entry.Value for length/offset entries is filled by <see cref="WriteTiff"/> through a callback.
    /// </summary>
    public static byte[] BuildTiff(bool littleEndian, IList<Func<long, uint, byte[]>> ifdBuilders, int totalDataSize)
    {
        // Two-pass: probe the callbacks to learn each IFD's entry count, lay the IFDs out starting
        // at offset 8, then let the callbacks fill in entries referencing the final data offset.
        // IFD size = 2 + n*12 + 4.
        int ifdStart = 8;
        var sizes = new List<int>();
        var entryCounts = new List<int>();
        foreach (var builder in ifdBuilders)
        {
            var probe = builder(0, 0);
            int count = probe.Length / 12;
            entryCounts.Add(count);
            sizes.Add(2 + count * 12 + 4);
        }

        int dataStart = ifdStart + sizes.Sum();
        var result = new byte[dataStart + totalDataSize];
        if (littleEndian)
        {
            result[0] = (byte)'I';
            result[1] = (byte)'I';
        }
        else
        {
            result[0] = (byte)'M';
            result[1] = (byte)'M';
        }
        WriteU16(result, 2, 42, littleEndian);
        WriteU32(result, 4, 8, littleEndian);

        int ifdOffset = ifdStart;
        for (int i = 0; i < ifdBuilders.Count; i++)
        {
            var entries = ifdBuilders[i](dataStart, (uint)dataStart);
            int count = entryCounts[i];
            WriteU16(result, ifdOffset, (ushort)count, littleEndian);
            Array.Copy(entries, 0, result, ifdOffset + 2, count * 12);
            uint next = i + 1 < ifdBuilders.Count ? (uint)(ifdOffset + sizes[i]) : 0;
            WriteU32(result, ifdOffset + 2 + count * 12, next, littleEndian);
            ifdOffset += sizes[i];
        }

        return result;
    }

    public static byte[] Entries(bool littleEndian, long dataStart, uint dataCursor, params Entry[] entries)
    {
        var bytes = new byte[entries.Length * 12];
        for (int i = 0; i < entries.Length; i++)
        {
            var e = entries[i];
            WriteU16(bytes, i * 12, e.Tag, littleEndian);
            WriteU16(bytes, i * 12 + 2, e.Type, littleEndian);
            WriteU32(bytes, i * 12 + 4, 1, littleEndian);
            if (e.Type == TypeShort)
                WriteU16(bytes, i * 12 + 8, (ushort)e.Value, littleEndian);
            else
                WriteU32(bytes, i * 12 + 8, e.Value, littleEndian);
        }
        return bytes;
    }

    public static void WriteU16(byte[] data, int offset, ushort value, bool little)
    {
        if (little)
        {
            data[offset] = (byte)value;
            data[offset + 1] = (byte)(value >> 8);
        }
        else
        {
            data[offset] = (byte)(value >> 8);
            data[offset + 1] = (byte)value;
        }
    }

    public static void WriteU32(byte[] data, int offset, uint value, bool little)
    {
        if (little)
        {
            data[offset] = (byte)value;
            data[offset + 1] = (byte)(value >> 8);
            data[offset + 2] = (byte)(value >> 16);
            data[offset + 3] = (byte)(value >> 24);
        }
        else
        {
            data[offset] = (byte)(value >> 24);
            data[offset + 1] = (byte)(value >> 16);
            data[offset + 2] = (byte)(value >> 8);
            data[offset + 3] = (byte)value;
        }
    }

    /// <summary>
    /// ARW-like TIFF: IFD0 PreviewImage (small), IFD1 thumbnail (small), IFD2 JpgFromRaw (full JPEG).
    /// Returns the file bytes and the appended raw JPEG bytes.
    /// </summary>
    public static byte[] BuildArwLikeFile(out byte[] rawJpeg)
    {
        byte[] preview = FixtureBytes("small.jpg");
        byte[] thumb = FixtureBytes("small.jpg");
        byte[] rawJpegBytes = FixtureBytes("sample-exif.jpg");
        rawJpeg = rawJpegBytes;

        int dataCursor = 0;
        int previewOffset = dataCursor; dataCursor += preview.Length;
        int thumbOffset = dataCursor; dataCursor += thumb.Length;
        int rawOffset = dataCursor; dataCursor += rawJpegBytes.Length;
        int totalData = dataCursor;

        // Precompute entry counts for layout, then build with real offsets.
        Func<long, uint, byte[]> ifd0 = (d, c) => Entries(true, d, c,
            new Entry(0x00FE, TypeLong, 1),
            new Entry(0x0201, TypeLong, (uint)(d + previewOffset)),
            new Entry(0x0202, TypeLong, (uint)preview.Length));
        Func<long, uint, byte[]> ifd1 = (d, c) => Entries(true, d, c,
            new Entry(0x0201, TypeLong, (uint)(d + thumbOffset)),
            new Entry(0x0202, TypeLong, (uint)thumb.Length));
        Func<long, uint, byte[]> ifd2 = (d, c) => Entries(true, d, c,
            new Entry(0x0100, TypeShort, 640),
            new Entry(0x0101, TypeShort, 480),
            new Entry(0x0103, TypeShort, 7),
            new Entry(0x0201, TypeLong, (uint)(d + rawOffset)),
            new Entry(0x0202, TypeLong, (uint)rawJpegBytes.Length));

        var file = BuildTiff(true, new[] { ifd0, ifd1, ifd2 }, totalData);
        int dataStart = file.Length - totalData;
        preview.CopyTo(file, dataStart + previewOffset);
        thumb.CopyTo(file, dataStart + thumbOffset);
        rawJpegBytes.CopyTo(file, dataStart + rawOffset);
        return file;
    }

    /// <summary>
    /// CR2-like TIFF: IFD0 with Compression=6 and a single JPEG strip (StripOffsets/StripByteCounts).
    /// </summary>
    public static byte[] BuildCr2LikeFile(out byte[] jpeg)
    {
        byte[] jpegBytes = FixtureBytes("sample-exif.jpg");
        jpeg = jpegBytes;
        int jpegOffset = 0;
        Func<long, uint, byte[]> ifd0 = (d, c) => Entries(true, d, c,
            new Entry(0x0100, TypeShort, 640),
            new Entry(0x0101, TypeShort, 480),
            new Entry(0x0103, TypeShort, 6),
            new Entry(0x0111, TypeLong, (uint)(d + jpegOffset)),
            new Entry(0x0117, TypeLong, (uint)jpegBytes.Length));
        var file = BuildTiff(true, new[] { ifd0 }, jpegBytes.Length);
        jpegBytes.CopyTo(file, file.Length - jpegBytes.Length);
        return file;
    }

    /// <summary>Big-endian TIFF with JpgFromRaw directly in IFD0 (e.g. Nikon NEF-like).</summary>
    public static byte[] BuildBigEndianRawFile(out byte[] jpeg)
    {
        byte[] jpegBytes = FixtureBytes("sample-exif.jpg");
        jpeg = jpegBytes;
        Func<long, uint, byte[]> ifd0 = (d, c) => Entries(false, d, c,
            new Entry(0x0100, TypeShort, 640),
            new Entry(0x0101, TypeShort, 480),
            new Entry(0x0201, TypeLong, (uint)d),
            new Entry(0x0202, TypeLong, (uint)jpegBytes.Length));
        var file = BuildTiff(false, new[] { ifd0 }, jpegBytes.Length);
        jpegBytes.CopyTo(file, file.Length - jpegBytes.Length);
        return file;
    }

    /// <summary>Fujifilm RAF-like header: JPEG offset at 84, length at 88 (big endian).</summary>
    public static byte[] BuildRafLikeFile(out byte[] jpeg)
    {
        jpeg = FixtureBytes("sample-exif.jpg");
        int offset = 512;
        var file = new byte[offset + jpeg.Length];
        Encoding.ASCII.GetBytes("FUJIFILMCCD-RAW ").CopyTo(file, 0);
        WriteU32(file, 84, (uint)offset, false);
        WriteU32(file, 88, (uint)jpeg.Length, false);
        jpeg.CopyTo(file, offset);
        return file;
    }

    /// <summary>
    /// CR3-like CRX container: "ftypcrx " header, a moov box wrapping a Canon uuid box, and inside it a
    /// PRVW box laid out like a real EOS R6 Mark III file:
    ///   [size u32][PRVW][version u32][u16][width u16][height u16][u16][length u32][payload padded to 4]
    /// <paramref name="payload"/> defaults to the fixture JPEG (a normal JPEG preview); pass a non-JPEG
    /// payload to model an HDR-PQ CR3 whose PRVW box carries HEVC instead. <paramref name="claimedLength"/>
    /// overrides the length field to build broken boxes.
    /// </summary>
    public static byte[] BuildCr3LikeFile(out byte[] jpeg, int width = 640, int height = 480,
        byte[] payload = null, int? claimedLength = null)
    {
        byte[] payloadBytes = payload ?? FixtureBytes("sample-exif.jpg");
        jpeg = payloadBytes;
        int padded = (payloadBytes.Length + 3) & ~3;

        // PRVW box: 8 (size + type) + 16 (version, flags, width, height, flags, length) + payload.
        int prvwSize = 8 + 16 + padded;
        int uuidSize = 8 + 16 + prvwSize;
        int moovSize = 8 + uuidSize;
        int headerSize = 24; // ftyp
        int mdatSize = 16;
        var file = new byte[headerSize + moovSize + mdatSize];

        // ftyp: [size][ftyp][major=crx ][minor=1][compatible=crx ][isom]
        WriteU32(file, 0, 24, false);
        Encoding.ASCII.GetBytes("ftypcrx ").CopyTo(file, 4);
        WriteU32(file, 12, 1, false);
        Encoding.ASCII.GetBytes("crx isom").CopyTo(file, 16);

        int moov = headerSize;
        WriteU32(file, moov, (uint)moovSize, false);
        Encoding.ASCII.GetBytes("moov").CopyTo(file, moov + 4);

        int uuid = moov + 8;
        WriteU32(file, uuid, (uint)uuidSize, false);
        Encoding.ASCII.GetBytes("uuid").CopyTo(file, uuid + 4);
        // Canon preview uuid (eaf42b5e1c984b88b9fbb7dc...) as seen in real CR3 files.
        new byte[] { 0xEA, 0xF4, 0x2B, 0x5E, 0x1C, 0x98, 0x4B, 0x88, 0xB9, 0xFB, 0xB7, 0xDC, 0x00, 0x00, 0x00, 0x01 }
            .CopyTo(file, uuid + 8);

        int prvw = uuid + 24;
        WriteU32(file, prvw, (uint)prvwSize, false);
        Encoding.ASCII.GetBytes("PRVW").CopyTo(file, prvw + 4);
        WriteU32(file, prvw + 8, 0, false);                         // version
        WriteU16(file, prvw + 12, 1, false);                        // flags
        WriteU16(file, prvw + 14, (ushort)width, false);
        WriteU16(file, prvw + 16, (ushort)height, false);
        WriteU16(file, prvw + 18, 1, false);                        // flags
        WriteU32(file, prvw + 20, (uint)(claimedLength ?? payloadBytes.Length), false);
        payloadBytes.CopyTo(file, prvw + 24);

        int mdat = headerSize + moovSize;
        WriteU32(file, mdat, (uint)mdatSize, false);
        Encoding.ASCII.GetBytes("mdat").CopyTo(file, mdat + 4);
        return file;
    }

    /// <summary>
    /// Builds a minimal uncompressed 16-bit linear RGB DNG (little endian, Photometric=34892,
    /// 3 samples of 16 bits) with the given strips/predictor and optional ColorMatrix1.
    /// </summary>
    public static byte[] BuildLinearDng(ushort[] rgb, int width, int height, int rowsPerStrip, int predictor,
        double[] colorMatrix1 = null, string model = "Linear Test DNG", ushort photometric = 34892)
    {
        bool little = true;
        int stripCount = (height + rowsPerStrip - 1) / rowsPerStrip;
        var stripOffsets = new uint[stripCount];
        var stripCounts = new uint[stripCount];
        var strips = new List<byte[]>();

        for (int s = 0; s < stripCount; s++)
        {
            int firstRow = s * rowsPerStrip;
            int rows = Math.Min(rowsPerStrip, height - firstRow);
            var strip = new byte[rows * width * 6];
            for (int r = 0; r < rows; r++)
            {
                int srcRow = firstRow + r;
                int rowStart = r * width * 6;
                ushort prevSample = 0;
                for (int x = 0; x < width; x++)
                {
                    int src = (srcRow * width + x) * 3;
                    int dst = rowStart + x * 6;
                    ushort rv = rgb[src], gv = rgb[src + 1], bv = rgb[src + 2];
                    if (predictor == 2)
                    {
                        // TIFF horizontal differencing: each 16-bit sample is stored as the
                        // difference from the immediately preceding sample in the row.
                        rv = (ushort)(rv - prevSample);
                        prevSample = rgb[src];
                        gv = (ushort)(gv - prevSample);
                        prevSample = rgb[src + 1];
                        bv = (ushort)(bv - prevSample);
                        prevSample = rgb[src + 2];
                    }
                    WriteU16(strip, dst, rv, little);
                    WriteU16(strip, dst + 2, gv, little);
                    WriteU16(strip, dst + 4, bv, little);
                }
            }
            strips.Add(strip);
            stripCounts[s] = (uint)strip.Length;
        }

        var entryDefs = new List<(ushort tag, ushort type, uint count, byte[] value)>();
        void AddScalar(ushort tag, ushort type, uint value)
        {
            var v = new byte[4];
            if (type == TypeShort) WriteU16(v, 0, (ushort)value, little);
            else WriteU32(v, 0, value, little);
            entryDefs.Add((tag, type, 1, v));
        }

        AddScalar(256, TypeLong, (uint)width);
        AddScalar(257, TypeLong, (uint)height);
        var bits = new byte[6];
        WriteU16(bits, 0, 16, little); WriteU16(bits, 2, 16, little); WriteU16(bits, 4, 16, little);
        entryDefs.Add((258, TypeShort, 3, bits));
        AddScalar(259, TypeShort, 1);
        AddScalar(262, TypeShort, photometric);
        entryDefs.Add((273, TypeLong, (uint)stripCount, null)); // filled below
        AddScalar(277, TypeShort, 3);
        AddScalar(278, TypeLong, (uint)rowsPerStrip);
        entryDefs.Add((279, TypeLong, (uint)stripCount, null)); // filled below
        AddScalar(284, TypeShort, 1);
        AddScalar(317, TypeShort, (uint)predictor);
        AddScalar(339, TypeShort, 1);
        var modelBytes = Encoding.ASCII.GetBytes(model + "\0");
        entryDefs.Add((50708, 2, (uint)modelBytes.Length, modelBytes));
        if (colorMatrix1 != null)
        {
            // ColorMatrix1 is SRATIONAL[18]: nine numerator/denominator pairs (the 3x3 matrix).
            var cm = new byte[18 * 4];
            for (int k = 0; k < 9; k++)
            {
                WriteU32(cm, (2 * k) * 4, unchecked((uint)(int)Math.Round(colorMatrix1[k] * 100000.0)), little);
                WriteU32(cm, (2 * k + 1) * 4, 100000u, little);
            }
            entryDefs.Add((50721, 10, 9, cm));
        }

        entryDefs.Sort((a, b) => a.tag.CompareTo(b.tag));
        int ifdSize = 2 + entryDefs.Count * 12 + 4;
        int extraSize = 0;
        var extraOffsets = new int[entryDefs.Count];
        for (int i = 0; i < entryDefs.Count; i++)
        {
            if (entryDefs[i].value != null && entryDefs[i].value.Length > 4)
            {
                extraOffsets[i] = extraSize;
                extraSize += (entryDefs[i].value.Length + 1) & ~1;
            }
            else extraOffsets[i] = -1;
        }

        int extraStart = 8 + ifdSize;
        int dataStart = extraStart + extraSize;
        uint cursor = (uint)dataStart;
        for (int s = 0; s < stripCount; s++)
        {
            stripOffsets[s] = cursor;
            cursor += stripCounts[s];
        }

        // Fill the strip array entries (out-of-line).
        for (int i = 0; i < entryDefs.Count; i++)
        {
            if (entryDefs[i].tag == 273)
            {
                var arr = new byte[stripCount * 4];
                for (int s = 0; s < stripCount; s++) WriteU32(arr, s * 4, stripOffsets[s], little);
                entryDefs[i] = (273, TypeLong, (uint)stripCount, arr);
            }
            else if (entryDefs[i].tag == 279)
            {
                var arr = new byte[stripCount * 4];
                for (int s = 0; s < stripCount; s++) WriteU32(arr, s * 4, stripCounts[s], little);
                entryDefs[i] = (279, TypeLong, (uint)stripCount, arr);
            }
        }

        // Recompute extra layout (strip arrays changed from null to arrays).
        extraSize = 0;
        for (int i = 0; i < entryDefs.Count; i++)
        {
            if (entryDefs[i].value != null && entryDefs[i].value.Length > 4)
            {
                extraOffsets[i] = extraSize;
                extraSize += (entryDefs[i].value.Length + 1) & ~1;
            }
            else extraOffsets[i] = -1;
        }
        extraStart = 8 + ifdSize;
        dataStart = extraStart + extraSize;

        long totalStripBytes = 0;
        for (int s = 0; s < stripCount; s++) totalStripBytes += stripCounts[s];
        var file = new byte[dataStart + (int)totalStripBytes];
        // Recompute strip offsets after final dataStart.
        uint dataCursor = (uint)dataStart;
        for (int s = 0; s < stripCount; s++)
        {
            stripOffsets[s] = dataCursor;
            dataCursor += stripCounts[s];
        }
        for (int i = 0; i < entryDefs.Count; i++)
        {
            if (entryDefs[i].tag == 273 || entryDefs[i].tag == 279)
            {
                var arr = entryDefs[i].value!;
                var src = entryDefs[i].tag == 273 ? stripOffsets : stripCounts;
                for (int s = 0; s < stripCount; s++) WriteU32(arr, s * 4, src[s], little);
            }
        }

        file[0] = (byte)'I'; file[1] = (byte)'I';
        WriteU16(file, 2, 42, little);
        WriteU32(file, 4, 8, little);
        WriteU16(file, 8, (ushort)entryDefs.Count, little);
        for (int i = 0; i < entryDefs.Count; i++)
        {
            int e = 10 + i * 12;
            WriteU16(file, e, entryDefs[i].tag, little);
            WriteU16(file, e + 2, entryDefs[i].type, little);
            WriteU32(file, e + 4, entryDefs[i].count, little);
            var value = entryDefs[i].value;
            if (value.Length <= 4)
                Array.Copy(value, 0, file, e + 8, value.Length);
            else
                WriteU32(file, e + 8, (uint)(extraStart + extraOffsets[i]), little);
        }
        WriteU32(file, 10 + entryDefs.Count * 12, 0, little);

        for (int i = 0; i < entryDefs.Count; i++)
        {
            var value = entryDefs[i].value;
            if (value.Length > 4)
                Array.Copy(value, 0, file, extraStart + extraOffsets[i], value.Length);
        }

        int offset = dataStart;
        foreach (var strip in strips)
        {
            strip.CopyTo(file, offset);
            offset += strip.Length;
        }
        return file;
    }

    /// <summary>
    /// Minimal JPEG with an APP1 EXIF segment carrying Orientation=<paramref name="orientation"/>
    /// and an SOF0 segment with the given size.
    /// </summary>
    /// <summary>
    /// TIFF with FocalLength and FocalPlaneXResolution / FocalPlaneResolutionUnit / ExifImageWidth /
    /// ExifImageHeight but no FocalLengthIn35mmFormat (0xA405) — the layout of Canon EOS 7D files —
    /// so the 35 mm equivalent has to be derived from the focal plane pixel density.
    /// </summary>
    public static byte[] BuildTiffWithFocalPlane(double focalMm, uint resolutionNumerator, uint resolutionDenominator,
        int pixelWidth, int pixelHeight, int resolutionUnitCode)
    {
        const int ifd0Offset = 8;
        const int ifd0Entries = 2;
        int exifOffset = ifd0Offset + 2 + ifd0Entries * 12 + 4;
        const int exifEntries = 6;
        int dataOffset = exifOffset + 2 + exifEntries * 12 + 4;

        int focalOff = dataOffset;
        int expOff = focalOff + 8;
        int resOff = expOff + 8;
        var file = new byte[resOff + 8];

        file[0] = (byte)'I'; file[1] = (byte)'I';
        WriteU16(file, 2, 42, true);
        WriteU32(file, 4, ifd0Offset, true);

        int p = ifd0Offset;
        WriteU16(file, p, ifd0Entries, true); p += 2;
        void Entry(ushort tag, ushort type, uint count, uint value)
        {
            WriteU16(file, p, tag, true);
            WriteU16(file, p + 2, type, true);
            WriteU32(file, p + 4, count, true);
            WriteU32(file, p + 8, value, true);
            p += 12;
        }
        Entry(0x0112, TypeShort, 1, 1);
        Entry(0x8769, TypeLong, 1, (uint)exifOffset);
        WriteU32(file, p, 0, true);

        p = exifOffset;
        WriteU16(file, p, exifEntries, true); p += 2;
        Entry(0x829A, TypeRational, 1, (uint)expOff);      // ExposureTime 1/250
        Entry(0x920A, TypeRational, 1, (uint)focalOff);    // FocalLength
        Entry(0xA002, TypeLong, 1, (uint)pixelWidth);      // ExifImageWidth
        Entry(0xA003, TypeLong, 1, (uint)pixelHeight);     // ExifImageHeight
        Entry(0xA20E, TypeRational, 1, (uint)resOff);      // FocalPlaneXResolution
        Entry(0xA210, TypeShort, 1, (uint)resolutionUnitCode); // FocalPlaneResolutionUnit
        WriteU32(file, p, 0, true);

        // Rationals are stored as whole units: focal 24 mm → 24/1; resolution × 1000 → 5715546/1000.
        WriteU32(file, focalOff, (uint)Math.Round(focalMm), true); WriteU32(file, focalOff + 4, 1, true);
        WriteU32(file, expOff, 1, true); WriteU32(file, expOff + 4, 250, true);
        WriteU32(file, resOff, resolutionNumerator, true); WriteU32(file, resOff + 4, resolutionDenominator, true);
        return file;
    }

    /// <summary>
    /// TIFF whose IFD0 itself holds LensModel (0xA434), BodySerialNumber (0xA431), ExposureMode (0xA402)
    /// and CustomRendered (0xA401) — the layout seen in in-camera Canon EOS 7D JPEGs (e.g. IMG_0107.JPG)
    /// — while the Exif IFD (0x8769) holds only ExposureTime / FNumber / ISO / DateTimeOriginal.
    /// </summary>
    public static byte[] BuildTiffWithLensInIfd0(string lensModel, int exposureMode, string bodySerialNumber,
        uint[] lensSpecNumerators = null, uint[] lensSpecDenominators = null)
    {
        byte[] make = Encoding.ASCII.GetBytes("Canon\0");
        byte[] model = Encoding.ASCII.GetBytes("EOS 7D\0");
        byte[] lens = Encoding.ASCII.GetBytes(lensModel + "\0");
        byte[] serial = Encoding.ASCII.GetBytes(bodySerialNumber + "\0");
        byte[] date = Encoding.ASCII.GetBytes("2016:02:15 12:38:18\0");
        bool hasLensSpec = lensSpecNumerators != null && lensSpecDenominators != null &&
                           lensSpecNumerators.Length == 4 && lensSpecDenominators.Length == 4;

        const int ifd0Offset = 8;
        int ifd0Entries = hasLensSpec ? 9 : 8;
        int exifOffset = ifd0Offset + 2 + ifd0Entries * 12 + 4;
        const int exifEntries = 4;
        int dataOffset = exifOffset + 2 + exifEntries * 12 + 4;

        int cursor = 0;
        int makeOff = dataOffset + cursor; cursor += make.Length;
        int modelOff = dataOffset + cursor; cursor += model.Length;
        int lensOff = dataOffset + cursor; cursor += lens.Length;
        int serialOff = dataOffset + cursor; cursor += serial.Length;
        int dateOff = dataOffset + cursor; cursor += date.Length;
        int expOff = dataOffset + cursor; cursor += 8;
        int fnumOff = dataOffset + cursor; cursor += 8;
        int lensSpecOff = dataOffset + cursor; if (hasLensSpec) cursor += 32;

        var file = new byte[dataOffset + cursor];
        file[0] = (byte)'I'; file[1] = (byte)'I';
        WriteU16(file, 2, 42, true);
        WriteU32(file, 4, ifd0Offset, true);

        int p = ifd0Offset;
        WriteU16(file, p, (ushort)ifd0Entries, true); p += 2;
        void Entry(ushort tag, ushort type, uint count, uint value)
        {
            WriteU16(file, p, tag, true);
            WriteU16(file, p + 2, type, true);
            WriteU32(file, p + 4, count, true);
            WriteU32(file, p + 8, value, true);
            p += 12;
        }
        Entry(0x010F, TypeAscii, (uint)make.Length, (uint)makeOff);
        Entry(0x0110, TypeAscii, (uint)model.Length, (uint)modelOff);
        Entry(0x0112, TypeShort, 1, 1);
        Entry(0x8769, TypeLong, 1, (uint)exifOffset);
        Entry(0xA401, TypeShort, 1, 0); // CustomRendered = Normal process
        Entry(0xA402, TypeShort, 1, (uint)exposureMode);
        Entry(0xA431, TypeAscii, (uint)serial.Length, (uint)serialOff);
        if (hasLensSpec)
            Entry(0xA432, TypeRational, 4, (uint)lensSpecOff); // LensSpecification: 4 RATIONALs
        Entry(0xA434, TypeAscii, (uint)lens.Length, (uint)lensOff);
        WriteU32(file, p, 0, true);

        p = exifOffset;
        WriteU16(file, p, exifEntries, true); p += 2;
        Entry(0x829A, TypeRational, 1, (uint)expOff);   // ExposureTime 1/6400
        Entry(0x829D, TypeRational, 1, (uint)fnumOff);  // FNumber 4/1
        Entry(0x8827, TypeShort, 1, 1250);              // ISO
        Entry(0x9003, TypeAscii, (uint)date.Length, (uint)dateOff);
        WriteU32(file, p, 0, true);

        make.CopyTo(file, makeOff);
        model.CopyTo(file, modelOff);
        lens.CopyTo(file, lensOff);
        serial.CopyTo(file, serialOff);
        date.CopyTo(file, dateOff);
        WriteU32(file, expOff, 1, true); WriteU32(file, expOff + 4, 6400, true);
        WriteU32(file, fnumOff, 4, true); WriteU32(file, fnumOff + 4, 1, true);
        if (hasLensSpec)
        {
            for (int i = 0; i < 4; i++)
            {
                WriteU32(file, lensSpecOff + i * 8, lensSpecNumerators[i], true);
                WriteU32(file, lensSpecOff + i * 8 + 4, lensSpecDenominators[i], true);
            }
        }
        return file;
    }

    /// <summary>
    /// Apple ProRAW-like DNG: IFD0 is an 8-bit RGB preview (BitsPerSample [8 8 8]) and tag 0x014A
    /// points to two SubIFDs — a full-size 10-bit LinearRaw SubIFD (photometric 34892) and a smaller
    /// 8-bit semantic mask (NewSubfileType 65540). Used to test SubIFD raw bit-depth detection.
    /// </summary>
    public static byte[] BuildDngLikeFileWithSubIfds(int rawBits, int maskBits)
    {
        const int ifd0Offset = 8;
        const int ifd0Entries = 9;
        int sub1 = ifd0Offset + 2 + ifd0Entries * 12 + 4;
        const int sub1Entries = 7;
        int sub2 = sub1 + 2 + sub1Entries * 12 + 4;
        const int sub2Entries = 5;
        int dataStart = sub2 + 2 + sub2Entries * 12 + 4;

        const int bits8Len = 6, subIfdArrayLen = 8, bitsRawLen = 6, pixelLen = 64;
        int bits8Off = dataStart;
        int subIfdArrayOff = bits8Off + bits8Len;
        int bitsRawOff = subIfdArrayOff + subIfdArrayLen;
        int pixelOff = bitsRawOff + bitsRawLen;
        var file = new byte[pixelOff + pixelLen];

        file[0] = (byte)'I'; file[1] = (byte)'I';
        WriteU16(file, 2, 42, true);
        WriteU32(file, 4, ifd0Offset, true);

        int p = ifd0Offset;
        WriteU16(file, p, ifd0Entries, true); p += 2;
        void Entry(ushort tag, ushort type, uint count, uint value)
        {
            WriteU16(file, p, tag, true);
            WriteU16(file, p + 2, type, true);
            WriteU32(file, p + 4, count, true);
            WriteU32(file, p + 8, value, true);
            p += 12;
        }
        Entry(0x00FE, TypeLong, 1, 0);                          // NewSubfileType: full image
        Entry(0x0100, TypeLong, 1, 4032);                       // ImageWidth
        Entry(0x0101, TypeLong, 1, 3024);                       // ImageLength
        Entry(0x0102, TypeShort, 3, (uint)bits8Off);            // BitsPerSample [8 8 8]
        Entry(0x0103, TypeShort, 1, 1);                         // Compression: none
        Entry(0x0106, TypeShort, 1, 2);                         // Photometric: RGB
        Entry(0x0111, TypeLong, 1, (uint)pixelOff);             // StripOffsets
        Entry(0x0117, TypeLong, 1, pixelLen);                   // StripByteCounts
        Entry(0x014A, TypeLong, 2, (uint)subIfdArrayOff);       // SubIFDs [sub1, sub2]
        WriteU32(file, p, 0, true);

        // SubIFD 1: full-size LinearRaw sensor data.
        p = sub1;
        WriteU16(file, p, sub1Entries, true); p += 2;
        Entry(0x00FE, TypeLong, 1, 0);
        Entry(0x0100, TypeLong, 1, 4032);
        Entry(0x0101, TypeLong, 1, 3024);
        Entry(0x0102, TypeShort, 3, (uint)bitsRawOff);
        Entry(0x0103, TypeShort, 1, 52546);                     // JPEG XL
        Entry(0x0106, TypeShort, 1, 34892);                     // LinearRaw
        Entry(0x0115, TypeShort, 1, 3);                         // SamplesPerPixel
        WriteU32(file, p, 0, true);

        // SubIFD 2: reduced-resolution semantic mask.
        p = sub2;
        WriteU16(file, p, sub2Entries, true); p += 2;
        Entry(0x00FE, TypeLong, 1, 65540);
        Entry(0x0100, TypeLong, 1, 2016);
        Entry(0x0101, TypeLong, 1, 1512);
        Entry(0x0102, TypeShort, 1, (uint)maskBits);
        Entry(0x0106, TypeShort, 1, 4);                         // Transparency mask
        WriteU32(file, p, 0, true);

        WriteU16(file, bits8Off, 8, true); WriteU16(file, bits8Off + 2, 8, true); WriteU16(file, bits8Off + 4, 8, true);
        WriteU32(file, subIfdArrayOff, (uint)sub1, true); WriteU32(file, subIfdArrayOff + 4, (uint)sub2, true);
        WriteU16(file, bitsRawOff, (ushort)rawBits, true);
        WriteU16(file, bitsRawOff + 2, (ushort)rawBits, true);
        WriteU16(file, bitsRawOff + 4, (ushort)rawBits, true);
        return file;
    }

    /// <summary>Minimal JPEG with an APP1 XMP segment carrying xmp:Rating (no EXIF).</summary>
    public static byte[] BuildJpegWithXmpRating(int rating, int width = 640, int height = 480)
    {
        string xml = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
                     "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmp:Rating=\"" + rating + "\"/>" +
                     "</rdf:RDF></x:xmpmeta>";
        byte[] header = Encoding.ASCII.GetBytes("http://ns.adobe.com/xap/1.0/\0");
        byte[] xmlBytes = Encoding.UTF8.GetBytes(xml);

        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0xFF, 0xD8 }, 0, 2);
        ms.Write(new byte[] { 0xFF, 0xE1 }, 0, 2);
        int app1Length = 2 + header.Length + xmlBytes.Length;
        ms.Write(new byte[] { (byte)(app1Length >> 8), (byte)app1Length }, 0, 2);
        ms.Write(header, 0, header.Length);
        ms.Write(xmlBytes, 0, xmlBytes.Length);
        ms.Write(new byte[] { 0xFF, 0xC0, 0x00, 0x11, 0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width,
            0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01 }, 0, 19);
        ms.Write(new byte[] { 0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00, 0xFF, 0xD9 }, 0, 12);
        return ms.ToArray();
    }

    public static byte[] BuildJpegWithOrientation(int orientation, int width, int height)
    {
        // APP1 payload: "Exif\0\0" + TIFF (II, 42, IFD0@8) + one IFD0 entry (0x0112 SHORT = orientation)
        var tiff = new byte[8 + 2 + 12 + 4];
        tiff[0] = (byte)'I'; tiff[1] = (byte)'I';
        WriteU16(tiff, 2, 42, true);
        WriteU32(tiff, 4, 8, true);
        WriteU16(tiff, 8, 1, true);
        WriteU16(tiff, 10, 0x0112, true);
        WriteU16(tiff, 12, TypeShort, true);
        WriteU32(tiff, 14, 1, true);
        WriteU16(tiff, 18, (ushort)orientation, true);
        WriteU32(tiff, 22, 0, true);

        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0xFF, 0xD8 }, 0, 2);
        // APP1
        ms.Write(new byte[] { 0xFF, 0xE1 }, 0, 2);
        int app1Length = 2 + 6 + tiff.Length;
        ms.Write(new byte[] { (byte)(app1Length >> 8), (byte)app1Length }, 0, 2);
        ms.Write(Encoding.ASCII.GetBytes("Exif\0\0"), 0, 6);
        ms.Write(tiff, 0, tiff.Length);
        // SOF0
        ms.Write(new byte[] { 0xFF, 0xC0, 0x00, 0x11, 0x08, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width,
            0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01 }, 0, 19);
        // SOS + EOI (not needed for header parsing)
        ms.Write(new byte[] { 0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00, 0xFF, 0xD9 }, 0, 12);
        return ms.ToArray();
    }

    /// <summary>
    /// Little-endian TIFF whose IFD0 points to a GPS IFD (0x8825) with latitude / longitude in
    /// degrees-minutes-seconds and N/S, E/W references.
    /// </summary>
    public static byte[] BuildTiffWithGps(double latitude, double longitude)
    {
        const int ifd0Offset = 8;
        const int ifd0Entries = 2;
        int gpsOffset = ifd0Offset + 2 + ifd0Entries * 12 + 4;
        const int gpsEntries = 4;
        int dataOffset = gpsOffset + 2 + gpsEntries * 12 + 4;
        int latOff = dataOffset;
        int lonOff = latOff + 24;
        var file = new byte[lonOff + 24];

        file[0] = (byte)'I'; file[1] = (byte)'I';
        WriteU16(file, 2, 42, true);
        WriteU32(file, 4, ifd0Offset, true);

        int p = ifd0Offset;
        WriteU16(file, p, ifd0Entries, true); p += 2;
        void Entry(ushort tag, ushort type, uint count, uint value)
        {
            WriteU16(file, p, tag, true);
            WriteU16(file, p + 2, type, true);
            WriteU32(file, p + 4, count, true);
            WriteU32(file, p + 8, value, true);
            p += 12;
        }
        Entry(0x0112, TypeShort, 1, 1);
        Entry(0x8825, TypeLong, 1, (uint)gpsOffset);
        WriteU32(file, p, 0, true);

        char latRef = latitude < 0 ? 'S' : 'N';
        char lonRef = longitude < 0 ? 'W' : 'E';
        p = gpsOffset;
        WriteU16(file, p, gpsEntries, true); p += 2;
        // ASCII refs are 2 bytes ("N\0") and fit inline in the 4-byte value field.
        Entry(0x0001, TypeAscii, 2, latRef);
        Entry(0x0002, TypeRational, 3, (uint)latOff);
        Entry(0x0003, TypeAscii, 2, lonRef);
        Entry(0x0004, TypeRational, 3, (uint)lonOff);
        WriteU32(file, p, 0, true);

        void WriteDms(int offset, double value)
        {
            value = Math.Abs(value);
            uint deg = (uint)Math.Floor(value);
            double remMinutes = (value - deg) * 60.0;
            uint min = (uint)Math.Floor(remMinutes);
            uint secScaled = (uint)Math.Round((remMinutes - min) * 60.0 * 10000.0);
            WriteU32(file, offset, deg, true); WriteU32(file, offset + 4, 1, true);
            WriteU32(file, offset + 8, min, true); WriteU32(file, offset + 12, 1, true);
            WriteU32(file, offset + 16, secScaled, true); WriteU32(file, offset + 20, 10000, true);
        }
        WriteDms(latOff, latitude);
        WriteDms(lonOff, longitude);
        return file;
    }
}
