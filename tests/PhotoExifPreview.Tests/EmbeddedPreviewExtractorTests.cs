using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class EmbeddedPreviewExtractorTests : IDisposable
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

    [Fact]
    public void PicksLargestJpegFromArwLikeIfdChain()
    {
        var file = TestFixtures.BuildArwLikeFile(out byte[] rawJpeg);
        var path = WriteTemp("sample.ARW", file);

        var preview = EmbeddedPreviewExtractor.TryExtract(path);

        Assert.NotNull(preview);
        Assert.Equal(640, preview.Width);
        Assert.Equal(480, preview.Height);
        Assert.Equal("JpgFromRaw", preview.Origin);
        Assert.Equal(2, preview.IfdIndex);
        Assert.Equal(rawJpeg, preview.Data);
    }

    [Fact]
    public void ReadsJpegStripFromCr2LikeIfd()
    {
        var file = TestFixtures.BuildCr2LikeFile(out byte[] jpeg);
        var path = WriteTemp("sample.CR2", file);

        var preview = EmbeddedPreviewExtractor.TryExtract(path);

        Assert.NotNull(preview);
        Assert.Equal("TIFF JPEG", preview.Origin);
        Assert.Equal(640, preview.Width);
        Assert.Equal(480, preview.Height);
        Assert.Equal(jpeg, preview.Data);
    }

    [Fact]
    public void ReadsBigEndianTiff()
    {
        var file = TestFixtures.BuildBigEndianRawFile(out byte[] jpeg);
        var path = WriteTemp("sample.NEF", file);

        var preview = EmbeddedPreviewExtractor.TryExtract(path);

        Assert.NotNull(preview);
        Assert.Equal(640, preview.Width);
        Assert.Equal(480, preview.Height);
        Assert.Equal(jpeg, preview.Data);
    }

    [Fact]
    public void ReadsFujifilmRafHeader()
    {
        var file = TestFixtures.BuildRafLikeFile(out byte[] jpeg);
        var path = WriteTemp("sample.RAF", file);

        var preview = EmbeddedPreviewExtractor.TryExtract(path);

        Assert.NotNull(preview);
        Assert.Equal("RAF JPEG", preview.Origin);
        Assert.Equal(640, preview.Width);
        Assert.Equal(jpeg, preview.Data);
    }

    [Fact]
    public void ReadsCr3JpegPreviewFromPrvwBox()
    {
        var file = TestFixtures.BuildCr3LikeFile(out byte[] jpeg);
        var path = WriteTemp("sample.CR3", file);

        var preview = EmbeddedPreviewExtractor.TryExtract(path);

        Assert.NotNull(preview);
        Assert.Equal("CR3 PRVW", preview.Origin);
        Assert.Equal(640, preview.Width);
        Assert.Equal(480, preview.Height);
        Assert.Equal(jpeg, preview.Data);
    }

    [Fact]
    public void IgnoresCr3PrvwBoxWithNonJpegPayload()
    {
        // HDR-PQ CR3: the PRVW payload starts with box headers (hvcC), not FF D8. The extractor must
        // return null so the pipeline hands the file to Cr3HevcPreview.
        var payload = new byte[4096];
        payload[3] = 24;
        System.Text.Encoding.ASCII.GetBytes("hvcC").CopyTo(payload, 4);
        var file = TestFixtures.BuildCr3LikeFile(out _, payload: payload);
        var path = WriteTemp("hdr-pq.CR3", file);

        Assert.Null(EmbeddedPreviewExtractor.TryExtract(path));
    }

    [Fact]
    public void IgnoresCr3PrvwBoxWhosePayloadRunsPastEndOfFile()
    {
        var file = TestFixtures.BuildCr3LikeFile(out _, claimedLength: 5_000_000);
        var path = WriteTemp("truncated.CR3", file);

        Assert.Null(EmbeddedPreviewExtractor.TryExtract(path));
    }

    [Fact]
    public void PicksLargestCr3JpegPreviewWhenSeveralPrvwBoxesExist()
    {
        var file = TestFixtures.BuildCr3LikeFile(out byte[] jpeg);
        // Append a second PRVW box with a smaller fixture JPEG (160 x 120) before mdat.
        byte[] small = TestFixtures.FixtureBytes("small.jpg");
        int padded = (small.Length + 3) & ~3;
        var extra = new byte[8 + 16 + padded];
        TestFixtures.WriteU32(extra, 0, (uint)extra.Length, false);
        System.Text.Encoding.ASCII.GetBytes("PRVW").CopyTo(extra, 4);
        TestFixtures.WriteU16(extra, 14, 160, false);
        TestFixtures.WriteU16(extra, 16, 120, false);
        TestFixtures.WriteU32(extra, 20, (uint)small.Length, false);
        small.CopyTo(extra, 24);
        var combined = file.Concat(extra).ToArray();
        var path = WriteTemp("two-previews.CR3", combined);

        var preview = EmbeddedPreviewExtractor.TryExtract(path);

        Assert.NotNull(preview);
        Assert.Equal(640, preview.Width);
        Assert.Equal(jpeg, preview.Data);
    }

    [Fact]
    public void Cr3JpegPreviewGoesThroughPipelineAsEmbeddedJpeg()
    {
        var file = TestFixtures.BuildCr3LikeFile(out byte[] jpeg);
        var path = WriteTemp("pipeline.CR3", file);

        var result = PreviewPipeline.Build(path);

        Assert.Equal(PreviewSourceKind.EmbeddedJpeg, result.Source);
        Assert.Equal(640, result.PixelWidth);
        Assert.Equal(480, result.PixelHeight);
        Assert.Equal(jpeg, result.JpegBytes);
        Assert.Equal(1, result.Orientation);
        Assert.False(result.ApplyOrientation);
    }

    [Fact]
    public void ReturnsNullForNonTiffFiles()
    {
        var path = WriteTemp("sample.bin", new byte[4096]);
        Assert.Null(EmbeddedPreviewExtractor.TryExtract(path));
        Assert.Null(EmbeddedPreviewExtractor.TryExtract(Path.Combine(_dir, "missing.ARW")));
    }

    [Fact]
    public void IgnoresCandidatesPointingOutsideTheFile()
    {
        // IFD0 claims a 640x480 JPEG at a huge offset: must not throw or read out of bounds.
        Func<long, uint, byte[]> ifd0 = (d, c) => TestFixtures.Entries(true, d, c,
            new TestFixtures.Entry(0x0201, TestFixtures.TypeLong, 0x70000000),
            new TestFixtures.Entry(0x0202, TestFixtures.TypeLong, 5000));
        var file = TestFixtures.BuildTiff(true, new[] { ifd0 }, 0);
        var path = WriteTemp("broken.ARW", file);

        Assert.Null(EmbeddedPreviewExtractor.TryExtract(path));
    }

    [Fact]
    public void CapturesIfd0OrientationForWindowSizing()
    {
        byte[] jpeg = TestFixtures.FixtureBytes("sample-exif.jpg");
        Func<long, uint, byte[]> ifd0 = (d, c) => TestFixtures.Entries(true, d, c,
            new TestFixtures.Entry(0x0112, TestFixtures.TypeShort, 6),
            new TestFixtures.Entry(0x0201, TestFixtures.TypeLong, (uint)d),
            new TestFixtures.Entry(0x0202, TestFixtures.TypeLong, (uint)jpeg.Length));
        var file = TestFixtures.BuildTiff(true, new[] { ifd0 }, jpeg.Length);
        jpeg.CopyTo(file, file.Length - jpeg.Length);
        var path = WriteTemp("rotated.ARW", file);

        var preview = EmbeddedPreviewExtractor.TryExtract(path);

        Assert.NotNull(preview);
        Assert.Equal(6, preview.RawOrientation);
        Assert.Equal(640, preview.Width);
    }

    [Fact]
    public void IgnoresLoopingIfdChain()
    {
        // IFD0 whose "next IFD" points back at itself: the visited set must stop the walk.
        var file = new byte[64];
        file[0] = (byte)'I'; file[1] = (byte)'I';
        TestFixtures.WriteU16(file, 2, 42, true);
        TestFixtures.WriteU32(file, 4, 8, true);
        TestFixtures.WriteU16(file, 8, 1, true);
        TestFixtures.WriteU16(file, 10, 0x0100, true);
        TestFixtures.WriteU16(file, 12, TestFixtures.TypeShort, true);
        TestFixtures.WriteU32(file, 14, 1, true);
        TestFixtures.WriteU16(file, 18, 100, true);
        TestFixtures.WriteU32(file, 20, 8, true); // next IFD -> itself
        var path = WriteTemp("loop.ARW", file);

        Assert.Null(EmbeddedPreviewExtractor.TryExtract(path));
    }
}
