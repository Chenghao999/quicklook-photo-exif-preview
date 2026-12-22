using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class XmpRatingWriterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("photoexif-rate-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static string SidecarXml(string body) =>
        "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>" +
        "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">" +
        "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        body +
        "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";

    [Fact]
    public void CreatesLightroomStyleSidecarAndReaderPicksItUp()
    {
        string photo = Path.Combine(_dir, "DSC0001.ARW");
        byte[] original = { 1, 2, 3, 4 };
        File.WriteAllBytes(photo, original);

        string written = XmpRatingWriter.SetRating(photo, 4);

        Assert.Equal(Path.Combine(_dir, "DSC0001.xmp"), written);
        Assert.True(File.Exists(written));
        Assert.Equal(original, File.ReadAllBytes(photo)); // the photo itself is untouched
        Assert.Equal(4, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void UpdatesExistingAttributeAndPreservesOtherXmpFields()
    {
        string photo = Path.Combine(_dir, "IMG_0001.CR3");
        File.WriteAllBytes(photo, new byte[32]);
        string sidecar = Path.Combine(_dir, "IMG_0001.xmp");
        File.WriteAllText(sidecar, SidecarXml(
            "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" " +
            "xmp:Rating=\"1\" xmp:Label=\"Red\"/>"));

        XmpRatingWriter.SetRating(photo, 5);

        string text = File.ReadAllText(sidecar);
        Assert.Contains("xmp:Rating=\"5\"", text);
        Assert.DoesNotContain("xmp:Rating=\"1\"", text);
        Assert.Contains("xmp:Label=\"Red\"", text);
        Assert.Equal(5, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void UpdatesElementFormRating()
    {
        string photo = Path.Combine(_dir, "elem.jpg");
        File.WriteAllBytes(photo, new byte[16]);
        string sidecar = Path.Combine(_dir, "elem.xmp");
        File.WriteAllText(sidecar, SidecarXml(
            "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\">" +
            "<xmp:Rating>2</xmp:Rating></rdf:Description>"));

        XmpRatingWriter.SetRating(photo, 3);

        string text = File.ReadAllText(sidecar);
        Assert.Contains("<xmp:Rating>3</xmp:Rating>", text);
        Assert.Equal(3, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void AddsRatingAttributeToSidecarWithoutRating()
    {
        string photo = Path.Combine(_dir, "norating.jpg");
        File.WriteAllBytes(photo, new byte[16]);
        string sidecar = Path.Combine(_dir, "norating.xmp");
        File.WriteAllText(sidecar, SidecarXml(
            "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmp:Label=\"Green\"/>"));

        XmpRatingWriter.SetRating(photo, 2);

        string text = File.ReadAllText(sidecar);
        Assert.Contains("xmp:Rating=\"2\"", text);
        Assert.Contains("xmp:Label=\"Green\"", text);
        Assert.Equal(2, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void DeclaresXmpNamespaceWhenAddingRatingToForeignSidecar()
    {
        string photo = Path.Combine(_dir, "foreign.jpg");
        File.WriteAllBytes(photo, new byte[16]);
        string sidecar = Path.Combine(_dir, "foreign.xmp");
        File.WriteAllText(sidecar, SidecarXml(
            "<rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" " +
            "dc:format=\"image/jpeg\"/>"));

        XmpRatingWriter.SetRating(photo, 1);

        string text = File.ReadAllText(sidecar);
        Assert.Contains("xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\"", text);
        Assert.Contains("dc:format=\"image/jpeg\"", text);
        Assert.Equal(1, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void UpdatesExistingFullNameSidecarInsteadOfCreatingAnother()
    {
        string photo = Path.Combine(_dir, "DSC.ARW");
        File.WriteAllBytes(photo, new byte[16]);
        string sidecar = photo + ".xmp";
        File.WriteAllText(sidecar, SidecarXml(
            "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmp:Rating=\"1\"/>"));

        string written = XmpRatingWriter.SetRating(photo, 3);

        Assert.Equal(sidecar, written);
        Assert.False(File.Exists(Path.Combine(_dir, "DSC.xmp")));
        Assert.Equal(3, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void ZeroWinsOverEmbeddedRating()
    {
        string photo = Path.Combine(_dir, "embedded.jpg");
        File.WriteAllBytes(photo, TestFixtures.BuildJpegWithXmpRating(3));
        Assert.Equal(3, ExifReader.Read(photo).Rating);

        XmpRatingWriter.SetRating(photo, 0);

        Assert.Equal(0, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void ClampsOutOfRangeValues()
    {
        string photo = Path.Combine(_dir, "clamp.jpg");
        File.WriteAllBytes(photo, new byte[16]);

        XmpRatingWriter.SetRating(photo, 9);
        Assert.Equal(5, ExifReader.Read(photo).Rating);

        XmpRatingWriter.SetRating(photo, -3);
        Assert.Equal(0, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void BrokenSidecarIsReplacedWithValidPacket()
    {
        string photo = Path.Combine(_dir, "broken.jpg");
        File.WriteAllBytes(photo, new byte[16]);
        string sidecar = Path.Combine(_dir, "broken.xmp");
        File.WriteAllText(sidecar, "not xml at all <<<");
        Assert.Null(ExifReader.Read(photo).Rating);

        XmpRatingWriter.SetRating(photo, 3);

        Assert.Equal(3, ExifReader.Read(photo).Rating);
    }

    [Fact]
    public void DiscoversSidecarAfterWriting()
    {
        string photo = Path.Combine(_dir, "flow.jpg");
        File.WriteAllBytes(photo, TestFixtures.FixtureBytes("small.jpg"));

        XmpRatingWriter.SetRating(photo, 2);
        Assert.Equal(2, ExifReader.Read(photo).Rating);

        XmpRatingWriter.SetRating(photo, 4);
        Assert.Equal(4, ExifReader.Read(photo).Rating);
    }
}
