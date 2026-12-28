using System.Buffers.Binary;
using System.Text;
using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class IccProfileTests
{
    // Apple Display P3 colour space colorants from an iPhone HEIC ICC profile (D50 PCS).
    private static readonly double[] P3R = { 0.51512, 0.24120, -0.00105 };
    private static readonly double[] P3G = { 0.29198, 0.69225, 0.04189 };
    private static readonly double[] P3B = { 0.15710, 0.06657, 0.78407 };

    private static readonly double[] SrgbR = { 0.4360747, 0.2225045, 0.0139322 };
    private static readonly double[] SrgbG = { 0.3850649, 0.7168786, 0.0971045 };
    private static readonly double[] SrgbB = { 0.1430804, 0.0606169, 0.7141733 };

    private static byte[] BuildP3Profile(string description = "Display P3")
    {
        return IccProfile.BuildMatrixProfile(description, P3R, P3G, P3B, 2.4, srgbToneCurve: true);
    }

    private static (byte r, byte g, byte b) Convert(IccProfile profile, byte r, byte g, byte b)
    {
        profile.ConvertPixel(ref r, ref g, ref b);
        return (r, g, b);
    }

    [Fact]
    public void ParsesBuiltMatrixProfile()
    {
        var bytes = BuildP3Profile();
        Assert.Equal("acsp", Encoding.ASCII.GetString(bytes, 36, 4));
        var profile = IccProfile.TryParse(bytes);
        Assert.NotNull(profile);
        Assert.Equal("Display P3", profile.Description);
        Assert.Equal("Display P3", profile.ShortName);
        Assert.True(profile.IsSupported);
        Assert.False(profile.IsSrgbEquivalent);
        Assert.True(profile.NeedsConversion);
        Assert.Same(bytes, profile.RawBytes);
    }

    [Fact]
    public void SrgbEquivalentProfileNeedsNoConversion()
    {
        // sRGB colorants + sRGB parametric curve (type 3), as in the official sRGB IEC61966-2.1 profile.
        var bytes = IccProfile.BuildMatrixProfile("sRGB IEC61966-2.1", SrgbR, SrgbG, SrgbB, 2.4, srgbToneCurve: true);
        var profile = IccProfile.TryParse(bytes);
        Assert.NotNull(profile);
        Assert.True(profile.IsSupported);
        Assert.True(profile.IsSrgbEquivalent);
        Assert.False(profile.NeedsConversion);

        var rgb = new byte[] { 12, 200, 77, 0, 0, 0, 255, 255, 255 };
        var copy = (byte[])rgb.Clone();
        profile.ConvertToSrgb(rgb, 3, 1);
        Assert.Equal(copy, rgb);
    }

    [Fact]
    public void DisplayP3RedBecomesMoreSaturatedSrgbRed()
    {
        var profile = IccProfile.TryParse(BuildP3Profile());
        var (r, g, b) = Convert(profile, 128, 0, 0);
        // P3's red primary is wider than sRGB, so a mid red gains red in sRGB (≈140).
        Assert.InRange(r, 139, 142);
        Assert.Equal(0, g);
        Assert.Equal(0, b);
    }

    [Fact]
    public void DisplayP3GreyStaysNeutral()
    {
        var profile = IccProfile.TryParse(BuildP3Profile());
        var (r, g, b) = Convert(profile, 128, 128, 128);
        Assert.Equal(r, g);
        Assert.Equal(g, b);
        Assert.InRange(r, 127, 129);
        Assert.Equal(((byte)0, (byte)0, (byte)0), Convert(profile, 0, 0, 0));
        Assert.Equal(((byte)255, (byte)255, (byte)255), Convert(profile, 255, 255, 255));
    }

    [Fact]
    public void ConvertsWholeRgbBufferInPlace()
    {
        var profile = IccProfile.TryParse(BuildP3Profile());
        var rgb = new byte[]
        {
            128, 0, 0,
            0, 0, 0,
            255, 255, 255,
        };
        profile.ConvertToSrgb(rgb, 3, 1);
        Assert.InRange(rgb[0], 139, 142);
        Assert.Equal(0, rgb[1]);
        Assert.Equal(0, rgb[2]);
        Assert.Equal(new byte[] { 0, 0, 0 }, rgb.Skip(3).Take(3).ToArray());
        Assert.Equal(new byte[] { 255, 255, 255 }, rgb.Skip(6).Take(3).ToArray());
    }

    [Fact]
    public void AdobeRgbBuiltInProfileIsUsable()
    {
        var profile = IccProfile.AdobeRgb;
        Assert.NotNull(profile);
        Assert.Equal("Adobe RGB (1998)", profile.Description);
        Assert.Equal("Adobe RGB", profile.ShortName);
        Assert.True(profile.IsSupported);
        Assert.True(profile.NeedsConversion);
        Assert.NotNull(profile.RawBytes);

        // Re-parsing the generated ICC bytes gives the same profile (valid ICC structure).
        var reparsed = IccProfile.TryParse(profile.RawBytes);
        Assert.Equal("Adobe RGB (1998)", reparsed.Description);
        Assert.True(reparsed.IsSupported);
        Assert.True(reparsed.NeedsConversion);

        // Neutral grey stays neutral; Adobe RGB gamma 2.2 makes mid grey slightly brighter in sRGB.
        var (r, g, b) = Convert(reparsed, 128, 128, 128);
        Assert.Equal(r, g);
        Assert.Equal(g, b);
        Assert.InRange(r, 127, 132);
        // White maps to white.
        Assert.Equal(((byte)255, (byte)255, (byte)255), Convert(reparsed, 255, 255, 255));
    }

    [Fact]
    public void RejectsNonIccBytesAndMarksUnsupportedProfiles()
    {
        Assert.Null(IccProfile.TryParse(null));
        Assert.Null(IccProfile.TryParse(new byte[10]));
        Assert.Null(IccProfile.TryParse(new byte[200]));

        // A valid ICC header without colourant / TRC tags: recognised, but not convertible.
        var bytes = BuildP3Profile("LUT-based profile");
        // Rename rXYZ -> xXYZ so the colorant tag is missing.
        int tagCount = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(128, 4));
        for (int i = 0; i < tagCount; i++)
        {
            int entry = 132 + i * 12;
            if (Encoding.ASCII.GetString(bytes, entry, 4) == "rXYZ")
            {
                Encoding.ASCII.GetBytes("xXYZ", 0, 4, bytes, entry);
                break;
            }
        }
        var profile = IccProfile.TryParse(bytes);
        Assert.NotNull(profile);
        Assert.Equal("LUT-based profile", profile.Description);
        Assert.False(profile.IsSupported);
        Assert.False(profile.NeedsConversion);
    }

    [Fact]
    public void ExtractsIccFromSplitJpegApp2Segments()
    {
        var icc = BuildP3Profile();
        int split = icc.Length / 2;
        byte[] part1 = icc.Take(split).ToArray();
        byte[] part2 = icc.Skip(split).ToArray();
        var jpeg = BuildJpegWithIccSegments(new[] { (2, 2, part2), (1, 2, part1) }, icc.Length);

        var extracted = IccExtractor.TryExtractFromJpeg(jpeg);
        Assert.NotNull(extracted);
        Assert.Equal(icc, extracted);
    }

    [Fact]
    public void JpegWithoutIccReturnsNull()
    {
        var jpeg = TestFixtures.FixtureBytes("sample-exif.jpg");
        Assert.Null(IccExtractor.TryExtractFromJpeg(jpeg));
    }

    [Fact]
    public void ExtractsIccFromHeifColrBox()
    {
        var icc = BuildP3Profile();
        var heif = BuildHeifWithColr("prof", icc);
        var extracted = IccExtractor.TryExtractFromHeif(heif);
        Assert.Equal(icc, extracted);

        var ricc = BuildHeifWithColr("rICC", icc);
        Assert.Equal(icc, IccExtractor.TryExtractFromHeif(ricc));
    }

    [Fact]
    public void ExtractsColorProfileThroughPipelineForJpegWithEmbeddedIcc()
    {
        var icc = BuildP3Profile();
        var fixture = TestFixtures.FixtureBytes("sample-exif.jpg");
        var jpeg = InsertAfterSoi(fixture, BuildIccApp2Segments(new[] { (1, 1, icc) }));
        string path = Path.Combine(Path.GetTempPath(), "gpscopy-icc-" + Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            File.WriteAllBytes(path, jpeg);
            var result = PreviewPipeline.Build(path, UiLanguage.Chinese);
            Assert.Null(result.ErrorMessage);
            Assert.True(result.IsOriginalFile);
            Assert.Equal("Display P3", result.ColorProfileName);
            Assert.NotNull(result.SourceIccProfile);
            Assert.Equal(icc, result.SourceIccProfile);
            Assert.Contains("Display P3 → sRGB", result.SourceDetail);
            Assert.Equal("Display P3", result.Metadata.IccProfile);
            var imageSection = Assert.Single(result.Metadata.Sections, s => s.Title == "图像与文件");
            Assert.Contains(imageSection.Items, i => i.Label == "ICC 配置文件" && i.Value == "Display P3");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SrgbJpegDoesNotAttachIccConversion()
    {
        string path = TestFixtures.FixturePath("sample-exif.jpg");
        var result = PreviewPipeline.Build(path, UiLanguage.Chinese);
        Assert.True(result.IsOriginalFile);
        Assert.Null(result.SourceIccProfile);
        Assert.DoesNotContain("→ sRGB", result.SourceDetail);
    }

    [Fact]
    public void ExifAdobeRgbTagFallsBackToBuiltInAdobeRgbProfile()
    {
        string path = Path.Combine(Path.GetTempPath(), "photomate-adobe-" + Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            File.WriteAllBytes(path, BuildJpegWithExifColorSpace(2));
            var result = PreviewPipeline.Build(path, UiLanguage.Chinese);
            Assert.Null(result.ErrorMessage);
            Assert.True(result.Metadata.ExifColorSpaceAdobeRgb);
            Assert.Equal(2, result.Metadata.ColorSpaceValue);
            Assert.Equal("Adobe RGB (1998)", result.ColorProfileName);
            Assert.NotNull(result.SourceIccProfile);
            Assert.Equal(IccProfile.AdobeRgb.RawBytes, result.SourceIccProfile);
            Assert.Contains("Adobe RGB → sRGB", result.SourceDetail);
            Assert.Null(result.Metadata.IccProfile);
            var imageSection = Assert.Single(result.Metadata.Sections, s => s.Title == "图像与文件");
            Assert.Contains(imageSection.Items, i => i.Label == "ICC 配置文件" && i.Value == "Adobe RGB（EXIF 标记）");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EmbeddedIccWinsOverExifColorSpace()
    {
        // Adobe RGB EXIF tag but an embedded sRGB-equivalent ICC: the ICC describes the pixels, so no conversion.
        var srgbIcc = IccProfile.BuildMatrixProfile("sRGB IEC61966-2.1", SrgbR, SrgbG, SrgbB, 2.4, srgbToneCurve: true);
        string path = Path.Combine(Path.GetTempPath(), "photomate-icc-tag-" + Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            File.WriteAllBytes(path, BuildJpegWithExifColorSpace(2, srgbIcc));
            var result = PreviewPipeline.Build(path, UiLanguage.Chinese);
            Assert.True(result.Metadata.ExifColorSpaceAdobeRgb);
            Assert.Equal("sRGB IEC61966-2.1", result.ColorProfileName);
            Assert.Null(result.SourceIccProfile);
            Assert.Equal("sRGB IEC61966-2.1", result.Metadata.IccProfile);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ------------------------------------------------------------------------------------
    // synthetic container builders
    // ------------------------------------------------------------------------------------

    private static byte[] BuildIccApp2Payload(int seq, int count, byte[] chunk)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0xFF, 0xE2 }, 0, 2);
        int length = 2 + 12 + 2 + chunk.Length;
        ms.Write(new byte[] { (byte)(length >> 8), (byte)length }, 0, 2);
        ms.Write(Encoding.ASCII.GetBytes("ICC_PROFILE\0"), 0, 12);
        ms.WriteByte((byte)seq);
        ms.WriteByte((byte)count);
        ms.Write(chunk, 0, chunk.Length);
        return ms.ToArray();
    }

    private static byte[] BuildIccApp2Segments((int seq, int count, byte[] chunk)[] segments)
    {
        using var ms = new MemoryStream();
        foreach (var seg in segments)
        {
            var payload = BuildIccApp2Payload(seg.seq, seg.count, seg.chunk);
            ms.Write(payload, 0, payload.Length);
        }
        return ms.ToArray();
    }

    private static byte[] InsertAfterSoi(byte[] jpeg, byte[] insert)
    {
        var result = new byte[2 + insert.Length + jpeg.Length - 2];
        result[0] = jpeg[0];
        result[1] = jpeg[1];
        Array.Copy(insert, 0, result, 2, insert.Length);
        Array.Copy(jpeg, 2, result, 2 + insert.Length, jpeg.Length - 2);
        return result;
    }

    private static byte[] BuildJpegWithIccSegments((int seq, int count, byte[] chunk)[] segments, int expectedIccLength)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0xFF, 0xD8 }, 0, 2);
        var iccSegments = BuildIccApp2Segments(segments);
        ms.Write(iccSegments, 0, iccSegments.Length);
        ms.Write(new byte[] { 0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00, 0xFF, 0xD9 }, 0, 12);
        return ms.ToArray();
    }

    private static byte[] BuildHeifWithColr(string colrType, byte[] icc)
    {
        using var ms = new MemoryStream();
        byte[] ftyp = { 0, 0, 0, 16, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'h', (byte)'e', (byte)'i', (byte)'c', 0, 0, 0, 0 };
        ms.Write(ftyp, 0, ftyp.Length);
        int payloadLength = 4 + icc.Length;
        uint boxSize = (uint)(8 + payloadLength);
        ms.Write(new byte[] { (byte)(boxSize >> 24), (byte)(boxSize >> 16), (byte)(boxSize >> 8), (byte)boxSize }, 0, 4);
        ms.Write(Encoding.ASCII.GetBytes("colr"), 0, 4);
        ms.Write(Encoding.ASCII.GetBytes(colrType), 0, 4);
        ms.Write(icc, 0, icc.Length);
        return ms.ToArray();
    }

    /// <summary>Minimal JPEG whose Exif IFD carries ColorSpace (0xA001), optionally with an embedded ICC APP2 segment.</summary>
    private static byte[] BuildJpegWithExifColorSpace(ushort colorSpace, byte[] icc = null)
    {
        const int ifd0Offset = 8;
        int exifOffset = ifd0Offset + 2 + 12 + 4; // one IFD0 entry pointing to the Exif IFD
        int total = exifOffset + 2 + 12 + 4;
        var tiff = new byte[total];
        tiff[0] = (byte)'I'; tiff[1] = (byte)'I';
        TestFixtures.WriteU16(tiff, 2, 42, true);
        TestFixtures.WriteU32(tiff, 4, ifd0Offset, true);
        // IFD0: ExifIFDPointer (0x8769)
        TestFixtures.WriteU16(tiff, ifd0Offset, 1, true);
        TestFixtures.WriteU16(tiff, ifd0Offset + 2, 0x8769, true);
        TestFixtures.WriteU16(tiff, ifd0Offset + 4, TestFixtures.TypeLong, true);
        TestFixtures.WriteU32(tiff, ifd0Offset + 6, 1, true);
        TestFixtures.WriteU32(tiff, ifd0Offset + 10, (uint)exifOffset, true);
        TestFixtures.WriteU32(tiff, ifd0Offset + 14, 0, true);
        // Exif IFD: ColorSpace (0xA001) SHORT = colorSpace
        TestFixtures.WriteU16(tiff, exifOffset, 1, true);
        TestFixtures.WriteU16(tiff, exifOffset + 2, 0xA001, true);
        TestFixtures.WriteU16(tiff, exifOffset + 4, TestFixtures.TypeShort, true);
        TestFixtures.WriteU32(tiff, exifOffset + 6, 1, true);
        TestFixtures.WriteU16(tiff, exifOffset + 10, colorSpace, true);
        TestFixtures.WriteU16(tiff, exifOffset + 12, 0, true);
        TestFixtures.WriteU32(tiff, exifOffset + 14, 0, true);

        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0xFF, 0xD8 }, 0, 2);
        if (icc != null)
        {
            var seg = BuildIccApp2Segments(new[] { (1, 1, icc) });
            ms.Write(seg, 0, seg.Length);
        }
        ms.Write(new byte[] { 0xFF, 0xE1 }, 0, 2);
        int app1Length = 2 + 6 + tiff.Length;
        ms.Write(new byte[] { (byte)(app1Length >> 8), (byte)app1Length }, 0, 2);
        ms.Write(Encoding.ASCII.GetBytes("Exif\0\0"), 0, 6);
        ms.Write(tiff, 0, tiff.Length);
        ms.Write(new byte[] { 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x01, 0xE0, 0x02, 0x80,
            0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01 }, 0, 19);
        ms.Write(new byte[] { 0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00, 0xFF, 0xD9 }, 0, 12);
        return ms.ToArray();
    }
}
