using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class LinearDngReaderTests : IDisposable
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

    private static byte Gamma(ushort linearValue)
    {
        double v = linearValue / 65535.0;
        double s = v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1.0 / 2.4) - 0.055;
        return (byte)Math.Round(Math.Clamp(s, 0, 1) * 255.0);
    }

    [Fact]
    public void DecodesLinearValuesWithSrgbTransferCurve()
    {
        const int width = 8, height = 4;
        ushort[] levels = { 0, 1024, 16384, 32768, 49152, 65535 };
        var rgb = new ushort[width * height * 3];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                ushort v = levels[(x + y) % levels.Length];
                int i = (y * width + x) * 3;
                rgb[i] = v; rgb[i + 1] = v; rgb[i + 2] = v;
            }

        var path = WriteTemp("gradient.dng", TestFixtures.BuildLinearDng(rgb, width, height, rowsPerStrip: 2, predictor: 1));

        var result = LinearDngReader.TryRead(path, out string error);

        Assert.Null(error);
        Assert.NotNull(result);
        Assert.Equal(width, result.Width);
        Assert.Equal(height, result.Height);
        Assert.Equal(width, result.SourceWidth);
        Assert.Equal(height, result.SourceHeight);
        Assert.False(result.Downscaled);
        Assert.False(result.ConvertedPrimaries);
        Assert.Equal("Linear Test DNG", result.Model);

        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                ushort v = levels[(x + y) % levels.Length];
                byte expected = Gamma(v);
                int i = (y * width + x) * 3;
                Assert.Equal(expected, result.RgbPixels[i]);
                Assert.Equal(expected, result.RgbPixels[i + 1]);
                Assert.Equal(expected, result.RgbPixels[i + 2]);
            }
    }

    [Fact]
    public void DecodesMultipleStripsAndHorizontalPredictor()
    {
        const int width = 21, height = 10;
        var random = new Random(12345);
        var rgb = new ushort[width * height * 3];
        for (int i = 0; i < rgb.Length; i++)
            rgb[i] = (ushort)random.Next(0, 65536);

        var path = WriteTemp("strips.dng", TestFixtures.BuildLinearDng(rgb, width, height, rowsPerStrip: 3, predictor: 2));

        var result = LinearDngReader.TryRead(path, out string error);

        Assert.Null(error);
        Assert.NotNull(result);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int src = (y * width + x) * 3;
                int dst = src;
                Assert.Equal(Gamma(rgb[src]), result.RgbPixels[dst]);
                Assert.Equal(Gamma(rgb[src + 1]), result.RgbPixels[dst + 1]);
                Assert.Equal(Gamma(rgb[src + 2]), result.RgbPixels[dst + 2]);
            }
    }

    [Fact]
    public void DownscalesLargeImagesToTheRequestedLongEdge()
    {
        const int width = 800, height = 400;
        var rgb = new ushort[width * height * 3];
        for (int i = 0; i < width * height; i++)
        {
            rgb[i * 3] = 65535;
            rgb[i * 3 + 1] = 0;
            rgb[i * 3 + 2] = 32768;
        }

        var path = WriteTemp("large.dng", TestFixtures.BuildLinearDng(rgb, width, height, rowsPerStrip: 128, predictor: 1));

        var result = LinearDngReader.TryRead(path, 200, out string error);

        Assert.Null(error);
        Assert.NotNull(result);
        Assert.True(result.Downscaled);
        Assert.Equal(200, result.Width);
        Assert.Equal(100, result.Height);
        Assert.Equal(800, result.SourceWidth);
        Assert.Equal(400, result.SourceHeight);
        Assert.Equal(200 * 100 * 3, result.RgbPixels.Length);
        Assert.Equal((byte)255, result.RgbPixels[0]);
        Assert.Equal((byte)0, result.RgbPixels[1]);
        Assert.Equal(Gamma(32768), result.RgbPixels[2]);
    }

    private static double[] SrgbMatrixAsRationals()
    {
        // ColorMatrix1 = XYZ -> linear sRGB (the identity case: conversion should be skipped).
        return new[]
        {
            3.2406, -1.5372, -0.4986,
            -0.9689, 1.8758, 0.0415,
            0.0557, -0.2040, 1.0570,
        };
    }

    private static double[] AdobeRgbMatrixAsRationals()
    {
        // ColorMatrix1 = XYZ -> linear Adobe RGB (approx. D65), as a wide-gamut example.
        return new[]
        {
            2.04159, -0.56501, -0.34473,
            -0.96924, 1.87597, 0.04156,
            0.01344, -0.11836, 1.01517,
        };
    }

    [Fact]
    public void SrgbColorMatrixIsIgnored()
    {
        var rgb = new ushort[] { 16384, 32768, 65535 };
        var file = TestFixtures.BuildLinearDng(rgb, 1, 1, rowsPerStrip: 1, predictor: 1, colorMatrix1: SrgbMatrixAsRationals());
        var path = WriteTemp("srgb-matrix.dng", file);

        var result = LinearDngReader.TryRead(path, out string error);

        Assert.Null(error);
        Assert.NotNull(result);
        Assert.False(result.ConvertedPrimaries);
        Assert.Equal(Gamma(16384), result.RgbPixels[0]);
        Assert.Equal(Gamma(32768), result.RgbPixels[1]);
        Assert.Equal(Gamma(65535), result.RgbPixels[2]);
    }

    [Fact]
    public void WideGamutColorMatrixConvertsPrimariesToSrgb()
    {
        // Mid-grey / white should remain neutral; a mid Adobe RGB primary must change.
        var neutral = new ushort[] { 32768, 32768, 32768 };
        var primary = new ushort[] { 32768, 0, 0 };

        var neutralPath = WriteTemp("adobe-white.dng",
            TestFixtures.BuildLinearDng(neutral, 1, 1, rowsPerStrip: 1, predictor: 1, colorMatrix1: AdobeRgbMatrixAsRationals()));
        var primaryPath = WriteTemp("adobe-red.dng",
            TestFixtures.BuildLinearDng(primary, 1, 1, rowsPerStrip: 1, predictor: 1, colorMatrix1: AdobeRgbMatrixAsRationals()));
        var plainPath = WriteTemp("plain-red.dng",
            TestFixtures.BuildLinearDng(primary, 1, 1, rowsPerStrip: 1, predictor: 1));

        var neutralResult = LinearDngReader.TryRead(neutralPath, out string e1);
        var primaryResult = LinearDngReader.TryRead(primaryPath, out string e2);
        var plainResult = LinearDngReader.TryRead(plainPath, out string e3);

        Assert.Null(e1); Assert.Null(e2); Assert.Null(e3);
        Assert.True(neutralResult.ConvertedPrimaries);
        Assert.True(primaryResult.ConvertedPrimaries);

        // Neutral stays neutral (within rounding of the matrix rows).
        byte neutralExpected = Gamma(32768);
        Assert.InRange(neutralResult.RgbPixels[0], (byte)(neutralExpected - 3), (byte)(neutralExpected + 3));
        Assert.InRange(neutralResult.RgbPixels[1], (byte)(neutralExpected - 3), (byte)(neutralExpected + 3));
        Assert.InRange(neutralResult.RgbPixels[2], (byte)(neutralExpected - 3), (byte)(neutralExpected + 3));

        // 50% linear Adobe RGB red -> linear sRGB red = 1.398 * 0.5 = 0.699 (sRGB ~218), whereas the
        // unconverted decode keeps 0.5 (sRGB ~188).
        Assert.InRange(primaryResult.RgbPixels[0], (byte)214, (byte)222);
        Assert.Equal(Gamma(32768), plainResult.RgbPixels[0]);
        Assert.True(Math.Abs(plainResult.RgbPixels[0] - primaryResult.RgbPixels[0]) >= 10);
    }

    [Fact]
    public void RejectsNonLinearDng()
    {
        // Photometric = 32803 (CFA) is a normal camera mosaic DNG, not a linear RGB image.
        var rgb = new ushort[] { 1000, 2000, 3000 };
        var path = WriteTemp("cfa.dng",
            TestFixtures.BuildLinearDng(rgb, 1, 1, rowsPerStrip: 1, predictor: 1, photometric: 32803));

        var result = LinearDngReader.TryRead(path, out _);

        Assert.Null(result);
    }

    [Fact]
    public void RejectsNonTiffData()
    {
        var path = WriteTemp("not-tiff.dng", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 });
        Assert.Null(LinearDngReader.TryRead(path, out _));
        Assert.Null(LinearDngReader.TryRead(Path.Combine(_dir, "missing.dng"), out _));
    }
}
