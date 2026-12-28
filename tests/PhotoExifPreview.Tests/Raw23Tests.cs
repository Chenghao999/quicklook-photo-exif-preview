using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class Raw23Tests
{
    // Linear sRGB -> XYZ (D65) and its inverse (XYZ -> linear sRGB).
    private static readonly double[] SrgbToXyz =
    {
        0.4124564, 0.3575761, 0.1804375,
        0.2126729, 0.7151522, 0.0721750,
        0.0193339, 0.1191920, 0.9503041,
    };
    private static readonly float[] XyzToSrgb =
    {
        3.2404542f, -1.5371385f, -0.4985314f,
        -0.9692660f, 1.8760108f, 0.0415560f,
        0.0556434f, -0.2040259f, 1.0572252f,
    };

    private static byte[] Pixels16(params ushort[] rgb)
    {
        var bytes = new byte[rgb.Length * 2];
        for (int i = 0; i < rgb.Length; i++)
        {
            bytes[i * 2] = (byte)(rgb[i] & 0xFF);
            bytes[i * 2 + 1] = (byte)(rgb[i] >> 8);
        }
        return bytes;
    }

    [Theory]
    [InlineData("A7V00001.ARW", true)]
    [InlineData("a7v.arw", true)]
    [InlineData("DSC_0001.NEF", true)]
    [InlineData("DSC_0001.nrw", true)]
    [InlineData("IMG_0001.CR3", false)]
    [InlineData("IMG_0001.JPG", false)]
    [InlineData("photo.dng", false)]
    public void CandidateExtensions(string path, bool expected)
    {
        Assert.Equal(expected, Raw23Decoder.IsCandidate(path));
    }

    [Fact]
    public void WithIdentityCameraMatrixOutputIsPlainSrgbEncode()
    {
        // cam_xyz = XYZ -> sRGB makes the normalised camera-to-sRGB matrix the identity.
        var src = Pixels16(
            14147, 14147, 14147,  // linear ~0.2159 -> sRGB ~128
            65535, 0, 0,
            0, 65535, 0,
            0, 0, 65535,
            0, 0, 0);

        var rgb = Raw23Decoder.ConvertLinearCameraToSrgb(src, 5, 1, XyzToSrgb);

        Assert.NotNull(rgb);
        Assert.Equal(15, rgb.Length);
        Assert.InRange(rgb[0], 127, 129);
        Assert.Equal(rgb[0], rgb[1]);
        Assert.Equal(rgb[1], rgb[2]);
        Assert.Equal(new byte[] { 255, 0, 0 }, rgb.Skip(3).Take(3).ToArray());
        Assert.Equal(new byte[] { 0, 255, 0 }, rgb.Skip(6).Take(3).ToArray());
        Assert.Equal(new byte[] { 0, 0, 255 }, rgb.Skip(9).Take(3).ToArray());
        Assert.Equal(new byte[] { 0, 0, 0 }, rgb.Skip(12).Take(3).ToArray());
    }

    [Fact]
    public void RowScalingOfCameraMatrixDoesNotChangeOutput()
    {
        // LibRaw / lumen-raw normalise the rows (white stays white), so per-row scale is irrelevant.
        var scaled = new float[9];
        float[] factors = { 2.0f, 0.5f, 3.0f };
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                scaled[r * 3 + c] = XyzToSrgb[r * 3 + c] * factors[r];

        var src = Pixels16(10000, 30000, 50000, 65535, 65535, 65535, 0, 0, 0);
        var a = Raw23Decoder.ConvertLinearCameraToSrgb(src, 3, 1, XyzToSrgb);
        var b = Raw23Decoder.ConvertLinearCameraToSrgb(src, 3, 1, scaled);
        Assert.Equal(a, b);
    }

    [Fact]
    public void NeutralSensorValuesMapToNeutralSrgbForAnyValidCameraMatrix()
    {
        // Typical camera matrix (rows need not be normalised).
        float[] cam =
        {
            2.0f, -0.9f, -0.2f,
            -0.4f, 1.6f, 0.1f,
            0.05f, -0.3f, 1.7f,
        };
        var src = Pixels16(32768, 32768, 32768, 65535, 65535, 65535, 0, 0, 0);
        var rgb = Raw23Decoder.ConvertLinearCameraToSrgb(src, 3, 1, cam);
        Assert.NotNull(rgb);
        Assert.InRange(rgb[0], 186, 190);
        Assert.Equal(rgb[0], rgb[1]);
        Assert.Equal(rgb[1], rgb[2]);
        Assert.Equal(new byte[] { 255, 255, 255 }, rgb.Skip(3).Take(3).ToArray());
        Assert.Equal(new byte[] { 0, 0, 0 }, rgb.Skip(6).Take(3).ToArray());
    }

    [Fact]
    public void InvalidInputsReturnNull()
    {
        var src = Pixels16(1, 2, 3);
        Assert.Null(Raw23Decoder.ConvertLinearCameraToSrgb(null, 1, 1, XyzToSrgb));
        Assert.Null(Raw23Decoder.ConvertLinearCameraToSrgb(src, 1, 1, null));
        Assert.Null(Raw23Decoder.ConvertLinearCameraToSrgb(src, 1, 1, new float[9])); // zero matrix
        Assert.Null(Raw23Decoder.ConvertLinearCameraToSrgb(src, 1, 1, new[] { float.NaN, 0, 0, 0, 1, 0, 0, 0, 1 }));
        Assert.Null(Raw23Decoder.ConvertLinearCameraToSrgb(src, 1, 1, new[] { 1f, 2, 3, 2, 4, 6, 3, 5, 7 })); // singular
        Assert.Null(Raw23Decoder.ConvertLinearCameraToSrgb(new byte[2], 1, 1, XyzToSrgb)); // too short
        Assert.Null(Raw23Decoder.ConvertLinearCameraToSrgb(src, 0, 1, XyzToSrgb));
    }

    [Fact]
    public void SrgbMatrixSanityCheck()
    {
        // Sanity check that our constants invert each other (rows sum to D65 white).
        Assert.InRange(SrgbToXyz[0] + SrgbToXyz[1] + SrgbToXyz[2], 0.95, 1.09);
    }
}
