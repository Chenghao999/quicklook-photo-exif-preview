using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class TiffSubIfdReaderTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("photoexif-subifd-").FullName;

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

    [Fact]
    public void ReadsTenBitLinearRawSubIfdAndIgnoresEightBitMask()
    {
        var path = WriteTemp("pro-raw.dng", TestFixtures.BuildDngLikeFileWithSubIfds(rawBits: 10, maskBits: 8));

        Assert.Equal(10, TiffSubIfdReader.TryGetRawBitsPerSample(path));
    }

    [Fact]
    public void ReadsCfaSubIfdDepth()
    {
        // 14-bit ARW-like depth in the first (LinearRaw/CFA) SubIFD.
        var path = WriteTemp("deep.dng", TestFixtures.BuildDngLikeFileWithSubIfds(rawBits: 14, maskBits: 8));

        Assert.Equal(14, TiffSubIfdReader.TryGetRawBitsPerSample(path));
    }

    [Fact]
    public void ReturnsNullWhenThereAreNoSubIfds()
    {
        var cr2 = TestFixtures.BuildCr2LikeFile(out _);
        var path = WriteTemp("no-subifd.cr2", cr2);

        Assert.Null(TiffSubIfdReader.TryGetRawBitsPerSample(path));
        Assert.Null(TiffSubIfdReader.TryGetRawBitsPerSample(Path.Combine(_dir, "missing.dng")));
        Assert.Null(TiffSubIfdReader.TryGetRawBitsPerSample(WriteTemp("zeros.bin", new byte[4096])));
    }

    [Fact]
    public void ExifReaderUsesSubIfdBitDepthForRawInsteadOfPreviewDepth()
    {
        // IFD0 preview says 8 8 8, but the sensor SubIFD is 10-bit: the RAW panel must report 10 bit.
        var path = WriteTemp("pro-raw.dng", TestFixtures.BuildDngLikeFileWithSubIfds(rawBits: 10, maskBits: 8));

        var meta = ExifReader.Read(path);

        Assert.Null(meta.Error);
        Assert.True(meta.IsRaw);
        Assert.Equal(10, meta.BitsPerSample);
        Assert.Equal("10-bit", meta.RawInfo);
    }
}
