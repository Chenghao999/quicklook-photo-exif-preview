using System.Buffers.Binary;
using System.Text;
using System.Threading;
using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class Cr3HevcTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("photoexif-tests-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private string WriteTemp(string name, byte[] data)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    // ------------------------------------------------------------------------------------
    // CR3 HEVC box parsing (pure managed)
    // ------------------------------------------------------------------------------------

    private static byte[] Box(string type, byte[] content)
    {
        var box = new byte[8 + content.Length];
        BinaryPrimitives.WriteUInt32BigEndian(box.AsSpan(0, 4), (uint)box.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(box, 4);
        content.CopyTo(box, 8);
        return box;
    }

    private static byte[] Concat(params byte[][] parts)
    {
        int total = parts.Sum(p => p.Length);
        var result = new byte[total];
        int offset = 0;
        foreach (var part in parts)
        {
            part.CopyTo(result, offset);
            offset += part.Length;
        }
        return result;
    }

    private static byte[] BuildHvcC(int nalLengthSize)
    {
        var content = new byte[23 + 3 + 5 + 3 + 4];
        // bytes 0..20: profile/tier/level/chroma/bit depth, values are not inspected by the parser
        content[16] = 1; // chromaFormat 4:2:0
        content[17] = 2; // bitDepthLumaMinus8 = 2 (10-bit)
        content[18] = 2;
        content[21] = (byte)((nalLengthSize - 1) & 3);
        content[22] = 2; // two parameter-set arrays
        int o = 23;
        // array 0: VPS (type 32), one NAL of 3 bytes
        content[o] = 0x20; content[o + 1] = 0; content[o + 2] = 1; o += 3;
        content[o] = 0; content[o + 1] = 3; o += 2;
        content[o] = 0x40; content[o + 1] = 0x01; content[o + 2] = 0x0C; o += 3;
        // array 1: SPS (type 33), one NAL of 2 bytes
        content[o] = 0x21; content[o + 1] = 0; content[o + 2] = 1; o += 3;
        content[o] = 0; content[o + 1] = 2; o += 2;
        content[o] = 0x42; content[o + 1] = 0x01;
        return content;
    }

    private static byte[] BuildImgd(int nalLengthSize, byte[] nal1, byte[] nal2, bool withLeadingLength)
    {
        using var ms = new MemoryStream();
        var lengthBytes = new byte[nalLengthSize];
        void WriteNal(byte[] nal)
        {
            if (nalLengthSize == 4) BinaryPrimitives.WriteUInt32BigEndian(lengthBytes, (uint)nal.Length);
            else if (nalLengthSize == 2) BinaryPrimitives.WriteUInt16BigEndian(lengthBytes, (ushort)nal.Length);
            else if (nalLengthSize == 3) { lengthBytes[0] = 0; lengthBytes[1] = (byte)(nal.Length >> 8); lengthBytes[2] = (byte)nal.Length; }
            else lengthBytes[0] = (byte)nal.Length;
            ms.Write(lengthBytes, 0, nalLengthSize);
            ms.Write(nal, 0, nal.Length);
        }

        if (withLeadingLength)
        {
            // the 4-byte prefix equals the length of the rest of the box content
            var rest = new MemoryStream();
            void WriteNalTo(Stream target, byte[] nal)
            {
                var lb = new byte[nalLengthSize];
                if (nalLengthSize == 4) BinaryPrimitives.WriteUInt32BigEndian(lb, (uint)nal.Length);
                else if (nalLengthSize == 2) BinaryPrimitives.WriteUInt16BigEndian(lb, (ushort)nal.Length);
                else if (nalLengthSize == 3) { lb[0] = 0; lb[1] = (byte)(nal.Length >> 8); lb[2] = (byte)nal.Length; }
                else lb[0] = (byte)nal.Length;
                target.Write(lb, 0, nalLengthSize);
                target.Write(nal, 0, nal.Length);
            }
            WriteNalTo(rest, nal1);
            WriteNalTo(rest, nal2);
            var restBytes = rest.ToArray();
            var prefix = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(prefix, (uint)restBytes.Length);
            return Concat(prefix, restBytes);
        }

        WriteNal(nal1);
        WriteNal(nal2);
        return ms.ToArray();
    }

    private static byte[] BuildColr(string fourcc, int primaries, int transfer, int matrix, bool fullRange)
    {
        var content = new byte[11];
        Encoding.ASCII.GetBytes(fourcc).CopyTo(content, 0);
        BinaryPrimitives.WriteUInt16BigEndian(content.AsSpan(4, 2), (ushort)primaries);
        BinaryPrimitives.WriteUInt16BigEndian(content.AsSpan(6, 2), (ushort)transfer);
        BinaryPrimitives.WriteUInt16BigEndian(content.AsSpan(8, 2), (ushort)matrix);
        content[10] = fullRange ? (byte)0x80 : (byte)0x00;
        return content;
    }

    /// <summary>
    /// Builds the first bytes of a CR3-like file: an optional PRVW box (HEVC or JPEG payload) and an
    /// optional THMB box, laid out as [size][type][version u32][u16][width u16][height u16][u16][length u32][payload].
    /// </summary>
    private static byte[] BuildCr3Head(string boxType, byte[] payload, int width, int height, byte[] ftypPrefix = null)
    {
        var box = new byte[16 + 8 + payload.Length];
        BinaryPrimitives.WriteUInt32BigEndian(box.AsSpan(0, 4), (uint)box.Length);
        Encoding.ASCII.GetBytes(boxType).CopyTo(box, 4);
        // bytes 8..11 version, 12..13 u16, 14..15 width, 16..17 height, 18..19 u16, 20..23 length, payload at 24
        // offsets: 0 size, 4 type, 8 version, 12 u16, 14 width, 16 height, 18 u16, 20 length, 24 payload
        BinaryPrimitives.WriteUInt16BigEndian(box.AsSpan(14, 2), (ushort)width);
        BinaryPrimitives.WriteUInt16BigEndian(box.AsSpan(16, 2), (ushort)height);
        BinaryPrimitives.WriteUInt32BigEndian(box.AsSpan(20, 4), (uint)payload.Length);
        payload.CopyTo(box, 24);
        var header = ftypPrefix ?? new byte[] { 0, 0, 0, 0x14, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'c', (byte)'r', (byte)'x', (byte)' ' };
        return Concat(header, box);
    }

    private static byte[] BuildHevcPayload(int nalLengthSize = 4, bool withLeadingLength = true)
    {
        var imgd = BuildImgd(nalLengthSize, new byte[] { 0x26, 0x01, 0xAA, 0xBB }, new byte[] { 0x02, 0x01, 0xCC }, withLeadingLength);
        return Concat(
            Box("hvcC", BuildHvcC(nalLengthSize)),
            Box("IMGD", imgd),
            Box("colr", BuildColr("nclx", 9, 16, 9, false)),
            new byte[] { 0x00, 0x00, 0x00, 0x08 }); // trailing filler box header without content is ignored
    }

    [Fact]
    public void ParsesPrvwHevcPayload()
    {
        var head = BuildCr3Head("PRVW", BuildHevcPayload(), 1620, 1080);

        var payload = Cr3HevcParser.Parse(head, head.Length);

        Assert.NotNull(payload);
        Assert.Equal(1620, payload.Width);
        Assert.Equal(1080, payload.Height);
        Assert.Equal(4, payload.Nals.Count);
        Assert.Equal(new byte[] { 0x40, 0x01, 0x0C }, payload.Nals[0]);       // VPS
        Assert.Equal(new byte[] { 0x42, 0x01 }, payload.Nals[1]);             // SPS
        Assert.Equal(new byte[] { 0x26, 0x01, 0xAA, 0xBB }, payload.Nals[2]); // picture NAL 1
        Assert.Equal(new byte[] { 0x02, 0x01, 0xCC }, payload.Nals[3]);       // picture NAL 2
        Assert.True(payload.HasColorInfo);
        Assert.Equal(9, payload.Primaries);
        Assert.Equal(16, payload.Transfer);
        Assert.Equal(9, payload.Matrix);
        Assert.False(payload.FullRange);
    }

    [Fact]
    public void ParsesThmbWhenNoPrvwAndHonoursTwoByteNalLengths()
    {
        var payloadBytes = BuildHevcPayload(nalLengthSize: 2, withLeadingLength: false);
        var head = BuildCr3Head("THMB", payloadBytes, 320, 214);

        var payload = Cr3HevcParser.Parse(head, head.Length);

        Assert.NotNull(payload);
        Assert.Equal(320, payload.Width);
        Assert.Equal(214, payload.Height);
        Assert.Equal(4, payload.Nals.Count);
        Assert.Equal(new byte[] { 0x26, 0x01, 0xAA, 0xBB }, payload.Nals[2]);
    }

    [Fact]
    public void ParsesFullRangeColrFlag()
    {
        var imgd = BuildImgd(4, new byte[] { 0x26, 0x01 }, new byte[] { 0x02, 0x01 }, withLeadingLength: true);
        var payloadBytes = Concat(
            Box("hvcC", BuildHvcC(4)),
            Box("IMGD", imgd),
            Box("colr", BuildColr("nclx", 1, 1, 1, true)));
        var head = BuildCr3Head("PRVW", payloadBytes, 640, 480);

        var payload = Cr3HevcParser.Parse(head, head.Length);

        Assert.NotNull(payload);
        Assert.True(payload.FullRange);
        Assert.Equal(1, payload.Primaries);
        Assert.Equal(1, payload.Transfer);
        Assert.Equal(1, payload.Matrix);
    }

    [Fact]
    public void IgnoresCr3WithJpegPreview()
    {
        // A normal CR3 has a JPEG in PRVW; it must not be treated as HEVC.
        var jpeg = new byte[64];
        jpeg[0] = 0xFF; jpeg[1] = 0xD8; jpeg[2] = 0xFF; jpeg[3] = 0xE1;
        var head = BuildCr3Head("PRVW", jpeg, 1620, 1080);

        Assert.Null(Cr3HevcParser.Parse(head, head.Length));
    }

    [Fact]
    public void RejectsTruncatedOrMissingPayload()
    {
        var payloadBytes = BuildHevcPayload();
        var head = BuildCr3Head("PRVW", payloadBytes, 1620, 1080);
        Assert.Null(Cr3HevcParser.Parse(head, 32)); // header claims a larger payload than we have
        Assert.Null(Cr3HevcParser.Parse(new byte[8], 8));
        Assert.Null(Cr3HevcParser.Parse(null, 0));
    }

    // ------------------------------------------------------------------------------------
    // HEVC colour conversion (direct Y'CbCr planes → sRGB, PQ → SDR)
    // ------------------------------------------------------------------------------------

    private static byte[] Plane10(int value, int width, int height, out int stride)
    {
        stride = width * 2;
        var plane = new byte[stride * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                BinaryPrimitives.WriteUInt16LittleEndian(plane.AsSpan(y * stride + x * 2, 2), (ushort)value);
        return plane;
    }

    private static byte[] Plane8(int value, int width, int height, out int stride)
    {
        stride = width;
        var plane = new byte[stride * height];
        for (int i = 0; i < plane.Length; i++) plane[i] = (byte)value;
        return plane;
    }

    private static byte[] ConvertUniform(int yCode, int cbCode, int crCode, int bits, int primaries, int transfer, int matrix, bool fullRange = false)
    {
        var y = bits > 8 ? Plane10(yCode, 2, 2, out int ys) : Plane8(yCode, 2, 2, out ys);
        var cb = bits > 8 ? Plane10(cbCode, 1, 1, out int cbs) : Plane8(cbCode, 1, 1, out cbs);
        var cr = bits > 8 ? Plane10(crCode, 1, 1, out int crs) : Plane8(crCode, 1, 1, out crs);
        return HevcColorConverter.ConvertToRgb24(
            y, ys, bits, 2, 2,
            cb, cbs, bits, 1, 1,
            cr, crs, bits, 1, 1,
            primaries, transfer, matrix, fullRange);
    }

    private static void AssertAllPixels(byte[] rgb, int width, int height, int r, int g, int b, int tolerance = 1)
    {
        Assert.Equal(width * height * 3, rgb.Length);
        for (int i = 0; i < width * height; i++)
        {
            Assert.InRange(rgb[i * 3], (byte)Math.Max(0, r - tolerance), (byte)Math.Min(255, r + tolerance));
            Assert.InRange(rgb[i * 3 + 1], (byte)Math.Max(0, g - tolerance), (byte)Math.Min(255, g + tolerance));
            Assert.InRange(rgb[i * 3 + 2], (byte)Math.Max(0, b - tolerance), (byte)Math.Min(255, b + tolerance));
        }
    }

    // Reference values were computed with lumen-raw's decode_hevc maths (float32 numpy), tolerance ±1.

    [Theory]
    // neutral PQ greys: Y' = 0.50, 0.58 and 0.25 on the limited 10-bit scale
    [InlineData(502, 512, 512, 9, 16, 9, 180, 180, 180)]
    [InlineData(572, 512, 512, 9, 16, 9, 246, 246, 246)]
    [InlineData(283, 512, 512, 9, 16, 9, 44, 44, 44)]
    // colour: Y'=0.50, Cb=-0.10, Cr=+0.25 (BT.2020 matrix + BT.2020 primaries)
    [InlineData(502, 422, 736, 9, 16, 9, 255, 0, 0)]
    // same colour with BT.709 matrix + primaries (kr/kb fall back, no primaries conversion)
    [InlineData(502, 422, 736, 1, 16, 1, 255, 112, 69)]
    // BT.2020 matrix with BT.709 primaries
    [InlineData(502, 422, 736, 1, 16, 9, 255, 97, 68)]
    // Y'=0.40, Cb=+0.30, Cr=-0.20 (BT.2020)
    [InlineData(414, 781, 333, 9, 16, 9, 0, 74, 255)]
    public void PqPreviewIsTonemappedLikeLumenRaw(int yCode, int cbCode, int crCode,
        int primaries, int transfer, int matrix, int r, int g, int b)
    {
        var rgb = ConvertUniform(yCode, cbCode, crCode, 10, primaries, transfer, matrix);
        AssertAllPixels(rgb, 2, 2, r, g, b, tolerance: 1);
    }

    [Fact]
    public void SdrPreviewUsesSignalledMatrixAndRange()
    {
        // Y'=0.50, Cb=-0.20, Cr=+0.30, BT.709 matrix & primaries, limited 10-bit → [248, 101, 33]
        AssertAllPixels(ConvertUniform(502, 333, 781, 10, 1, 1, 1), 2, 2, 248, 101, 33, 1);
        // Y'=0.30, Cb=+0.25, Cr=-0.25 → [0, 94, 195]
        AssertAllPixels(ConvertUniform(327, 736, 288, 10, 1, 1, 1), 2, 2, 0, 94, 195, 1);
        // 8-bit neutral grey: Y=16+0.5*219=125.5 → 126, Cb=Cr=128 → 128
        AssertAllPixels(ConvertUniform(126, 128, 128, 8, 1, 1, 1), 2, 2, 128, 128, 128, 1);
        // BT.2020 matrix + primaries: Y'=0.50, Cb=-0.20, Cr=+0.30 → converted to BT.709 ≈ [255, 30, 0]
        AssertAllPixels(ConvertUniform(502, 333, 781, 10, 9, 1, 9), 2, 2, 255, 30, 0, 2);
    }

    [Fact]
    public void UpsamplesChromaPerColumn()
    {
        const int width = 4, height = 2;
        var y = Plane10(502, width, height, out int ys);
        // chroma 2x1: left column warm (Cb=333, Cr=781), right column cool (Cb=736, Cr=288)
        var cb = Plane10(333, 2, 1, out int cbs);
        var cr = Plane10(781, 2, 1, out int crs);
        BinaryPrimitives.WriteUInt16LittleEndian(cb.AsSpan(2, 2), 736);
        BinaryPrimitives.WriteUInt16LittleEndian(cr.AsSpan(2, 2), 288);

        var rgb = HevcColorConverter.ConvertToRgb24(
            y, ys, 10, width, height,
            cb, cbs, 10, 2, 1,
            cr, crs, 10, 2, 1,
            1, 1, 1, false);

        for (int row = 0; row < height; row++)
        {
            for (int x = 0; x < 2; x++)
            {
                int o = (row * width + x) * 3;
                Assert.InRange(rgb[o], (byte)247, (byte)249);
                Assert.InRange(rgb[o + 1], (byte)100, (byte)102);
                Assert.InRange(rgb[o + 2], (byte)32, (byte)34);
            }
            for (int x = 2; x < width; x++)
            {
                // Y'=0.50, Cb=+0.25, Cr=-0.25, BT.709 limited → [27, 145, 246]
                int o = (row * width + x) * 3;
                Assert.InRange(rgb[o], (byte)26, (byte)28);
                Assert.InRange(rgb[o + 1], (byte)144, (byte)146);
                Assert.InRange(rgb[o + 2], (byte)245, (byte)247);
            }
        }
    }

    [Fact]
    public void PqHelpersMatchReferencePoints()
    {
        Assert.Equal(0, HevcColorConverter.PqToLinear(0), 6);
        Assert.InRange(HevcColorConverter.PqToLinear(1.0), 9900, 10000);
        // PQ signal 1.0 → 10 000 nits → roll-off approaches but never exceeds 1.0.
        Assert.True(HevcColorConverter.SdrToneMap(100000) <= 1.0);
        Assert.InRange(HevcColorConverter.SdrToneMap(100000), 0.999, 1.0);
        // Below the knee (0.8 × 203 nits) the mapping is linear.
        Assert.Equal(0.8, HevcColorConverter.SdrToneMap(0.8 * 203), 6);
        Assert.Equal(0.4, HevcColorConverter.SdrToneMap(0.4 * 203), 6);
    }

    // ------------------------------------------------------------------------------------
    // pipeline behaviour
    // ------------------------------------------------------------------------------------

    [Fact]
    public void PipelineFallsBackGracefullyForCr3WithoutUsableDecoder()
    {
        var head = BuildCr3Head("PRVW", BuildHevcPayload(), 1620, 1080);
        var path = WriteTemp("hevc.cr3", head);

        var result = PreviewPipeline.Build(path);

        // On macOS libde265 is unavailable and on Windows the synthetic NALs do not form a picture:
        // in both cases the pipeline must fall through to the WIC fallback without throwing.
        Assert.Null(result.ErrorMessage);
        Assert.True(result.IsOriginalFile);
        Assert.Equal(PreviewSourceKind.OriginalFile, result.Source);
        Assert.NotNull(result.Warning);
        Assert.Contains("RAW", result.Warning);
    }

    [Fact]
    public void PipelineHonoursCancellation()
    {
        var path = WriteTemp("cancel.ARW", TestFixtures.BuildArwLikeFile(out _));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => PreviewPipeline.Build(path, UiLanguage.English, cts.Token));
    }
}
