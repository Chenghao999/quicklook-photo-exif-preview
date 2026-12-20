using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class JpegProbeTests
{
    [Fact]
    public void ReadsSizeFromFixtureJpeg()
    {
        var jpeg = TestFixtures.FixtureBytes("sample-exif.jpg");
        Assert.True(JpegProbe.IsJpeg(jpeg, 0, jpeg.Length));
        Assert.True(JpegProbe.TryGetSize(jpeg, out int width, out int height));
        Assert.Equal(640, width);
        Assert.Equal(480, height);
    }

    [Fact]
    public void ReadsSmallFixtureSize()
    {
        var jpeg = TestFixtures.FixtureBytes("small.jpg");
        Assert.True(JpegProbe.TryGetSize(jpeg, out int width, out int height));
        Assert.Equal(160, width);
        Assert.Equal(120, height);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(8)]
    public void ReadsOrientationFromApp1(int orientation)
    {
        var jpeg = TestFixtures.BuildJpegWithOrientation(orientation, 400, 300);
        Assert.Equal(orientation, JpegProbe.GetOrientation(jpeg));
        Assert.True(JpegProbe.TryGetSize(jpeg, out int width, out int height));
        Assert.Equal(400, width);
        Assert.Equal(300, height);
    }

    [Fact]
    public void NonJpegDataIsRejected()
    {
        Assert.False(JpegProbe.TryGetSize(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, out _, out _));
        Assert.False(JpegProbe.IsJpeg(new byte[] { 0x00, 0x01, 0x02 }, 0, 3));
        Assert.Equal(1, JpegProbe.GetOrientation(new byte[] { 0x00, 0x01, 0x02 }));
    }

    [Fact]
    public void TruncatedJpegDoesNotThrow()
    {
        var jpeg = TestFixtures.FixtureBytes("sample-exif.jpg");
        var truncated = new byte[10];
        Array.Copy(jpeg, truncated, truncated.Length);
        Assert.False(JpegProbe.TryGetSize(truncated, out _, out _));
        Assert.Equal(1, JpegProbe.GetOrientation(truncated));
    }
}
