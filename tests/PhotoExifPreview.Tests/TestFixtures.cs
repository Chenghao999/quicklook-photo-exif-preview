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
    /// Minimal JPEG with an APP1 EXIF segment carrying Orientation=<paramref name="orientation"/>
    /// and an SOF0 segment with the given size.
    /// </summary>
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
}
