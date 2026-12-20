using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class PreviewPipelineTests : IDisposable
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
    public void StandardJpegIsShownThroughWicWithExif()
    {
        var result = PreviewPipeline.Build(TestFixtures.FixturePath("sample-exif.jpg"));

        Assert.Null(result.ErrorMessage);
        Assert.True(result.IsOriginalFile);
        Assert.Equal(PreviewSourceKind.OriginalFile, result.Source);
        Assert.Equal(PhotoKind.Jpeg, result.Kind);
        Assert.False(result.ApplyOrientation);
        Assert.Equal("Sony ILCE-7M5", result.Metadata.CameraDisplay);
    }

    [Fact]
    public void ArwLikeRawUsesEmbeddedFullSizeJpeg()
    {
        var file = TestFixtures.BuildArwLikeFile(out byte[] rawJpeg);
        var path = WriteTemp("sample.ARW", file);

        var result = PreviewPipeline.Build(path);

        Assert.Null(result.ErrorMessage);
        Assert.Equal(PreviewSourceKind.EmbeddedJpeg, result.Source);
        Assert.Equal(640, result.PixelWidth);
        Assert.Equal(480, result.PixelHeight);
        Assert.Equal(rawJpeg, result.JpegBytes);
        Assert.False(result.IsOriginalFile);
        Assert.Contains("JpgFromRaw", result.SourceDetail);
        Assert.Contains("全尺寸", result.SourceDetail);
    }

    [Fact]
    public void Cr2LikeRawUsesJpegStrip()
    {
        var file = TestFixtures.BuildCr2LikeFile(out byte[] jpeg);
        var path = WriteTemp("sample.CR2", file);

        var result = PreviewPipeline.Build(path);

        Assert.Null(result.ErrorMessage);
        Assert.Equal(PreviewSourceKind.EmbeddedJpeg, result.Source);
        Assert.Equal(jpeg, result.JpegBytes);
        Assert.Contains("TIFF JPEG Strip", result.SourceDetail);
    }

    [Fact]
    public void PngIsRoutedAsOriginalFile()
    {
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
        var path = WriteTemp("tiny.png", png);
        var result = PreviewPipeline.Build(path);
        Assert.True(result.IsOriginalFile);
        Assert.Equal(PhotoKind.Png, result.Kind);
    }

    [Fact]
    public void RawWithoutEmbeddedPreviewFallsBackToWicOriginalFile()
    {
        // Valid TIFF header but no JPEG candidate. On non-Windows LibRaw is unavailable, so the
        // pipeline falls back to letting the UI decode the original file through WIC and keeps a
        // readable warning about the RAW decoders that were skipped/failed.
        Func<long, uint, byte[]> ifd0 = (d, c) => TestFixtures.Entries(true, d, c,
            new TestFixtures.Entry(0x0100, TestFixtures.TypeShort, 100),
            new TestFixtures.Entry(0x0101, TestFixtures.TypeShort, 100));
        var file = TestFixtures.BuildTiff(true, new[] { ifd0 }, 0);
        var path = WriteTemp("no-preview.ARW", file);

        var onWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;
        if (onWindows)
            return; // On Windows the LibRaw runtime may legitimately decode the file itself.

        var result = PreviewPipeline.Build(path);
        Assert.Null(result.ErrorMessage);
        Assert.True(result.IsOriginalFile);
        Assert.True(result.HasPreview);
        Assert.Equal(PreviewSourceKind.OriginalFile, result.Source);
        Assert.NotNull(result.Warning);
        Assert.Contains("无法解码此 RAW", result.Warning);
    }

    [Fact]
    public void LinearSixteenBitDngIsDecodedByBuiltInReader()
    {
        const int width = 32, height = 16;
        var rgb = new ushort[width * height * 3];
        for (int i = 0; i < width * height; i++)
        {
            rgb[i * 3] = 16384;
            rgb[i * 3 + 1] = 32768;
            rgb[i * 3 + 2] = 65535;
        }
        var file = TestFixtures.BuildLinearDng(rgb, width, height, rowsPerStrip: 8, predictor: 1);
        var path = WriteTemp("rendered.dng", file);

        var result = PreviewPipeline.Build(path);

        Assert.Null(result.ErrorMessage);
        Assert.Equal(PhotoKind.Raw, result.Kind);
        Assert.Equal(PreviewSourceKind.LinearDng, result.Source);
        Assert.Equal(width, result.PixelWidth);
        Assert.Equal(height, result.PixelHeight);
        Assert.Equal(width * height * 3, result.RgbPixels.Length);
        Assert.False(result.IsOriginalFile);
        Assert.Contains("16-bit", result.SourceDetail);
        // sanity: sRGB-encoded 50% linear is ~188
        Assert.InRange(result.RgbPixels[0], (byte)136, (byte)138);
        Assert.InRange(result.RgbPixels[1], (byte)187, (byte)189);
        Assert.Equal((byte)255, result.RgbPixels[2]);
    }

    [Fact]
    public void EnglishSourceLabelsAreUsedWhenEnglishIsRequested()
    {
        var arwFile = TestFixtures.BuildArwLikeFile(out _);
        var arwPath = WriteTemp("english.ARW", arwFile);
        var raw = PreviewPipeline.Build(arwPath, UiLanguage.English);
        Assert.Equal("Camera embedded JPEG", raw.SourceLabel);
        Assert.Contains("full size", raw.SourceDetail);

        var rgb = new ushort[] { 16384, 32768, 65535 };
        var dngPath = WriteTemp("english-linear.dng",
            TestFixtures.BuildLinearDng(rgb, 1, 1, rowsPerStrip: 1, predictor: 1));
        var linear = PreviewPipeline.Build(dngPath, UiLanguage.English);
        Assert.Equal("16-bit linear DNG", linear.SourceLabel);
        Assert.Contains("16-bit RGB", linear.SourceDetail);

        var jpeg = PreviewPipeline.Build(TestFixtures.FixturePath("sample-exif.jpg"), UiLanguage.English);
        Assert.Equal("Original file", jpeg.SourceLabel);
        Assert.Contains(jpeg.Metadata.Sections, s => s.Title == "Shooting");
    }

    // --- orientation resolution (same rules as lumen-raw) ---------------------------------

    [Fact]
    public void Cr2PreviewStoredSidewaysInheritsRawOrientation()
    {
        // Canon CR2: raw 5184x3456 with Orientation=6; embedded JPEG has no orientation tag.
        var metadata = new PhotoMetadata { Width = 5184, Height = 3456, Orientation = 6 };
        int orientation = PreviewPipeline.ResolveEmbeddedOrientation(1, 6, 5184, 3456, metadata);
        Assert.Equal(6, orientation);
    }

    [Fact]
    public void AlreadyUprightPreviewIgnoresSidewaysRawTag()
    {
        // Raw is 7008x4672 with Orientation=6 (upright is portrait 4672x7008); the embedded
        // preview is already portrait, so it must not be rotated again.
        var metadata = new PhotoMetadata { Width = 7008, Height = 4672, Orientation = 6 };
        int orientation = PreviewPipeline.ResolveEmbeddedOrientation(1, 6, 4672, 7008, metadata);
        Assert.Equal(1, orientation);
    }

    [Fact]
    public void LandscapeArwNeedsNoRotation()
    {
        var metadata = new PhotoMetadata { Width = 7008, Height = 4672, Orientation = 1 };
        Assert.Equal(1, PreviewPipeline.ResolveEmbeddedOrientation(1, 1, 7008, 4672, metadata));
    }

    [Fact]
    public void PortraitArwPreviewStoredSidewaysIsRotated()
    {
        var metadata = new PhotoMetadata { Width = 7008, Height = 4672, Orientation = 8 };
        Assert.Equal(8, PreviewPipeline.ResolveEmbeddedOrientation(1, 8, 7008, 4672, metadata));
        Assert.Equal(1, PreviewPipeline.ResolveEmbeddedOrientation(1, 8, 4672, 7008, metadata));
    }

    [Fact]
    public void DngWithOwnJpegOrientationTagUsesIt()
    {
        // iPhone DNG: raw Orientation=6, embedded JPEG carries its own Orientation=6 tag, 4032x3024.
        var metadata = new PhotoMetadata { Width = 4032, Height = 3024, Orientation = 6 };
        Assert.Equal(6, PreviewPipeline.ResolveEmbeddedOrientation(6, 6, 4032, 3024, metadata));
    }

    [Fact]
    public void SidewaysJpegTagOnAlreadyUprightPreviewIsIgnored()
    {
        var metadata = new PhotoMetadata { Width = 6000, Height = 4000, Orientation = 6 };
        Assert.Equal(1, PreviewPipeline.ResolveEmbeddedOrientation(6, 6, 4000, 6000, metadata));
    }

    [Fact]
    public void NonSidewaysJpegOrientationTagIsHonoured()
    {
        var metadata = new PhotoMetadata { Width = 4032, Height = 3024, Orientation = 3 };
        Assert.Equal(3, PreviewPipeline.ResolveEmbeddedOrientation(3, 3, 4032, 3024, metadata));
    }

    // --- optional real-camera verification -------------------------------------------------

    [Fact]
    public void RealSonyA7M5Arw_WhenProvidedViaEnvironment()
    {
        // Set PHOTOEXIF_TEST_ARW to a real Sony ARW (e.g. ILCE-7M5) to run this end-to-end check.
        // The file is never committed; without the variable the test passes without assertions.
        var path = Environment.GetEnvironmentVariable("PHOTOEXIF_TEST_ARW");
        if (string.IsNullOrEmpty(path))
            return;
        Assert.True(File.Exists(path), "PHOTOEXIF_TEST_ARW 指向的文件不存在：" + path);

        var result = PreviewPipeline.Build(path);

        Assert.Null(result.ErrorMessage);
        Assert.Equal(PhotoKind.Raw, result.Kind);
        Assert.Equal(PreviewSourceKind.EmbeddedJpeg, result.Source);
        Assert.NotNull(result.JpegBytes);
        Assert.True(JpegProbe.IsJpeg(result.JpegBytes, 0, result.JpegBytes.Length));
        Assert.True(JpegProbe.TryGetSize(result.JpegBytes, out int width, out int height));
        Assert.Equal(result.PixelWidth, width);
        Assert.Equal(result.PixelHeight, height);
        Assert.True(result.PixelWidth >= 4000 && result.PixelHeight >= 3000);

        var meta = result.Metadata;
        Assert.Null(meta.Error);
        Assert.Contains("ILCE-7M5", meta.Model);
        Assert.Contains("Sony", meta.CameraDisplay);
        Assert.False(string.IsNullOrEmpty(meta.Shutter));
        Assert.False(string.IsNullOrEmpty(meta.Aperture));
        Assert.False(string.IsNullOrEmpty(meta.Iso));
        Assert.False(string.IsNullOrEmpty(meta.Focal));
        Assert.NotNull(meta.ExposureComp);
        Assert.NotNull(meta.DateTimeDisplay);
        Assert.Equal(14, meta.BitsPerSample);
        Assert.Contains("Sony Lossless Compressed RAW 2", meta.RawInfo);
        Assert.Equal(7008, meta.Width);
        Assert.Equal(4672, meta.Height);
    }
}
