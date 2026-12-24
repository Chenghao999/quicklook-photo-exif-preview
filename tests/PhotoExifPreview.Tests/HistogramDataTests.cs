using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class HistogramDataTests
{
    [Fact]
    public void CountsRgbAndLuminanceBinsFromBgraPixels()
    {
        // 2 x 2 BGRA: black, white, red, green.
        byte[] pixels =
        {
            0, 0, 0, 255,         255, 255, 255, 255,
            0, 0, 255, 255,       0, 255, 0, 255,
        };

        var histogram = HistogramData.FromBgra(pixels, 2, 2, 2 * 4);

        Assert.Equal(4, histogram.SampleCount);
        Assert.Equal(2, histogram.Red[0]);
        Assert.Equal(2, histogram.Red[255]);
        Assert.Equal(2, histogram.Green[0]);
        Assert.Equal(2, histogram.Green[255]);
        Assert.Equal(3, histogram.Blue[0]);
        Assert.Equal(1, histogram.Blue[255]);

        // Rec.709 luma: black 0, white 255, red ~53, green ~182.
        Assert.Equal(1, histogram.Luminance[0]);
        Assert.Equal(1, histogram.Luminance[53]);
        Assert.Equal(1, histogram.Luminance[182]);
        Assert.Equal(1, histogram.Luminance[255]);
        Assert.Equal(3, histogram.MaxValue);
    }

    [Fact]
    public void SupportsThreeByteBgrBuffers()
    {
        byte[] pixels =
        {
            255, 0, 0, // blue
            0, 0, 255, // red
        };

        var histogram = HistogramData.FromBgra(pixels, 2, 1, 2 * 3, bytesPerPixel: 3);

        Assert.Equal(2, histogram.SampleCount);
        Assert.Equal(1, histogram.Blue[255]);
        Assert.Equal(1, histogram.Red[255]);
        Assert.Equal(1, histogram.Red[0]);
    }

    [Fact]
    public void SubSamplesLargeImagesWithinTheBudget()
    {
        int width = 100, height = 100;
        byte[] pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 200;      // B
            pixels[i + 1] = 100;  // G
            pixels[i + 2] = 50;   // R
            pixels[i + 3] = 255;
        }

        var histogram = HistogramData.FromBgra(pixels, width, height, width * 4, maxSamples: 1000);

        Assert.True(histogram.SampleCount > 0);
        Assert.True(histogram.SampleCount <= 1000);
        Assert.Equal(histogram.SampleCount, histogram.Red[50]);
        Assert.Equal(histogram.SampleCount, histogram.Green[100]);
        Assert.Equal(histogram.SampleCount, histogram.Blue[200]);
    }

    [Fact]
    public void RejectsInvalidBuffers()
    {
        Assert.Throws<ArgumentNullException>(() => HistogramData.FromBgra(null, 1, 1, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => HistogramData.FromBgra(new byte[4], 0, 1, 4));
        Assert.Throws<ArgumentException>(() => HistogramData.FromBgra(new byte[3], 2, 2, 8));
    }
}
