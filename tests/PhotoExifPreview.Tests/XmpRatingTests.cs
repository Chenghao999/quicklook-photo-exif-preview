using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class XmpRatingTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("photoexif-xmp-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static string SidecarXml(int rating) =>
        "<?xpacket begin=\"\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>" +
        "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">" +
        "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmp:Rating=\"" + rating + "\"/>" +
        "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";

    [Fact]
    public void ReadsRatingFromLightroomStyleSidecar()
    {
        string photo = Path.Combine(_dir, "IMG_0001.CR3");
        File.WriteAllBytes(photo, new byte[32]);
        File.WriteAllText(Path.Combine(_dir, "IMG_0001.xmp"), SidecarXml(4));

        var meta = ExifReader.Read(photo);

        Assert.Equal(4, meta.Rating);
    }

    [Fact]
    public void ReadsRatingFromSidecarNamedWithFullFileName()
    {
        string photo = Path.Combine(_dir, "DSC0001.ARW");
        File.WriteAllBytes(photo, new byte[32]);
        File.WriteAllText(photo + ".xmp", SidecarXml(2));

        var meta = ExifReader.Read(photo);

        Assert.Equal(2, meta.Rating);
    }

    [Fact]
    public void ReadsRatingEmbeddedInXmpOfTheFileItself()
    {
        string photo = Path.Combine(_dir, "embedded.jpg");
        File.WriteAllBytes(photo, TestFixtures.BuildJpegWithXmpRating(3));

        var meta = ExifReader.Read(photo);

        Assert.Equal(3, meta.Rating);
    }

    [Fact]
    public void SidecarRatingWinsOverEmbeddedRating()
    {
        string photo = Path.Combine(_dir, "both.jpg");
        File.WriteAllBytes(photo, TestFixtures.BuildJpegWithXmpRating(2));
        File.WriteAllText(Path.Combine(_dir, "both.xmp"), SidecarXml(5));

        var meta = ExifReader.Read(photo);

        Assert.Equal(5, meta.Rating);
    }

    [Fact]
    public void SidecarWithoutRatingFallsBackToEmbeddedXmp()
    {
        string photo = Path.Combine(_dir, "fallback.jpg");
        File.WriteAllBytes(photo, TestFixtures.BuildJpegWithXmpRating(4));
        // A sidecar that only carries other XMP fields (no xmp:Rating).
        File.WriteAllText(Path.Combine(_dir, "fallback.xmp"),
            "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
            "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmp:Label=\"Red\"/>" +
            "</rdf:RDF></x:xmpmeta>");

        var meta = ExifReader.Read(photo);

        Assert.Equal(4, meta.Rating);
    }

    [Fact]
    public void BrokenSidecarAndUnratedPhotoGiveNoRating()
    {
        string photo = Path.Combine(_dir, "broken.jpg");
        File.WriteAllBytes(photo, TestFixtures.FixtureBytes("small.jpg"));
        File.WriteAllText(Path.Combine(_dir, "broken.xmp"), "not xml at all <<<");

        var meta = ExifReader.Read(photo);

        Assert.Null(meta.Rating);
    }

    [Fact]
    public void DiskCacheRoundTripsRating()
    {
        string photo = Path.Combine(_dir, "rated.jpg");
        File.WriteAllBytes(photo, TestFixtures.BuildJpegWithXmpRating(5));
        var built = PreviewPipeline.Build(photo, UiLanguage.English);
        Assert.Equal(5, built.Metadata.Rating);

        string cacheDir = Path.Combine(_dir, "disk");
        new PreviewDiskCache(cacheDir).Save(photo, UiLanguage.English, built);
        Assert.True(new PreviewDiskCache(cacheDir).TryLoad(photo, UiLanguage.English, out var loaded));
        Assert.Equal(5, loaded.Metadata.Rating);
    }
}
