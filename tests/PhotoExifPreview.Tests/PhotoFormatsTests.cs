using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class PhotoFormatsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("photoexif-tests-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Theory]
    [InlineData("a.arw", true)]
    [InlineData("a.ARW", true)]
    [InlineData("a.cr2", true)]
    [InlineData("a.cr3", true)]
    [InlineData("a.nef", true)]
    [InlineData("a.raf", true)]
    [InlineData("a.dng", true)]
    [InlineData("a.jpg", true)]
    [InlineData("a.JPEG", true)]
    [InlineData("a.png", true)]
    [InlineData("a.tif", true)]
    [InlineData("a.tiff", true)]
    [InlineData("a.heic", true)]
    [InlineData("a.heif", true)]
    [InlineData("a.avif", true)]
    [InlineData("a.webp", true)]
    [InlineData("a.txt", false)]
    [InlineData("a.pdf", false)]
    [InlineData("a.mp4", false)]
    [InlineData("a.exe", false)]
    public void SupportedExtensions(string name, bool expected)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 });
        Assert.Equal(expected, PhotoFormats.CanHandle(path));
    }

    [Fact]
    public void DirectoriesAndMissingFilesAreRejected()
    {
        var dir = Path.Combine(_dir, "folder.arw");
        Directory.CreateDirectory(dir);
        Assert.False(PhotoFormats.CanHandle(dir));
        Assert.False(PhotoFormats.CanHandle(Path.Combine(_dir, "missing.arw")));
        Assert.False(PhotoFormats.CanHandle(""));
    }

    [Fact]
    public void RawExtensionsMapToRawKind()
    {
        Assert.Equal(PhotoKind.Raw, PhotoFormats.GetKind("C:\\photos\\A7V06409.ARW"));
        Assert.Equal(PhotoKind.Jpeg, PhotoFormats.GetKind("photo.JPG"));
        Assert.Equal(PhotoKind.Heif, PhotoFormats.GetKind("photo.heic"));
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1 }, PhotoKind.Jpeg)]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, PhotoKind.Png)]
    [InlineData(new byte[] { 0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00 }, PhotoKind.Tiff)]
    [InlineData(new byte[] { 0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08 }, PhotoKind.Tiff)]
    [InlineData(new byte[] { 0x49, 0x49, 0x52, 0x4F, 0x08, 0x00, 0x00, 0x00 }, PhotoKind.Raw)] // ORF
    [InlineData(new byte[] { 0x46, 0x55, 0x4A, 0x49, 0x46, 0x49, 0x4C, 0x4D, 0x43, 0x43, 0x44, 0x2D, 0x52, 0x41, 0x57, 0x20 }, PhotoKind.Raw)] // RAF
    public void SniffsMagicNumbers(byte[] header, PhotoKind expected)
    {
        Assert.Equal(expected, PhotoFormats.Sniff(header, header.Length));
    }

    [Fact]
    public void SniffsIsoBmffBrands()
    {
        static byte[] Ftyp(string brand)
        {
            var bytes = new byte[16];
            bytes[3] = 0x14;
            System.Text.Encoding.ASCII.GetBytes("ftyp").CopyTo(bytes, 4);
            System.Text.Encoding.ASCII.GetBytes(brand).CopyTo(bytes, 8);
            return bytes;
        }

        Assert.Equal(PhotoKind.Heif, PhotoFormats.Sniff(Ftyp("heic"), 16));
        Assert.Equal(PhotoKind.Avif, PhotoFormats.Sniff(Ftyp("avif"), 16));
        Assert.Equal(PhotoKind.Raw, PhotoFormats.Sniff(Ftyp("crx "), 16));
        Assert.Equal(PhotoKind.Unknown, PhotoFormats.Sniff(Ftyp("isom"), 16));
    }

    [Fact]
    public void ExtensionlessFileIsSniffed()
    {
        var path = Path.Combine(_dir, "noext");
        File.WriteAllBytes(path, TestFixtures.FixtureBytes("sample-exif.jpg"));
        Assert.True(PhotoFormats.CanHandle(path));
        Assert.Equal(PhotoKind.Jpeg, PhotoFormats.GetKind(path));
    }
}
