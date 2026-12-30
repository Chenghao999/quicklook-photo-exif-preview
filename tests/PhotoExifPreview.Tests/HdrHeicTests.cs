using System.Text;
using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class HdrHeicTests
{
    private const string AppleXmp =
        "<x:xmpmeta><rdf:RDF><rdf:Description xmlns:HDRGainMap=\"http://ns.apple.com/HDRGainMap/1.0/\">" +
        "<HDRGainMap:HDRGainMapVersion>131072</HDRGainMap:HDRGainMapVersion>" +
        "<HDRGainMap:HDRGainMapHeadroom>5.300947</HDRGainMap:HDRGainMapHeadroom>" +
        "</rdf:Description></rdf:RDF></x:xmpmeta>";

    [Fact]
    public void ParsesAppleGainMapXmpFromRawBytes()
    {
        var bytes = Encoding.ASCII.GetBytes("junk" + AppleXmp + "more");
        double headroom;
        int version;
        Assert.True(HdrHeic.TryParseAppleGainMap(bytes, out headroom, out version));
        Assert.Equal(5.300947, headroom, 5);
        Assert.Equal(131072, version);
    }

    [Fact]
    public void MissingOrInvalidGainMapReturnsFalse()
    {
        double headroom;
        int version;
        Assert.False(HdrHeic.TryParseAppleGainMap(null, out headroom, out version));
        Assert.False(HdrHeic.TryParseAppleGainMap(Encoding.ASCII.GetBytes("<x:xmpmeta/>"), out headroom, out version));
        Assert.False(HdrHeic.TryParseAppleGainMap(Encoding.ASCII.GetBytes(
            "<HDRGainMap:HDRGainMapHeadroom>nan</HDRGainMap:HDRGainMapHeadroom>"), out headroom, out version));
        Assert.False(HdrHeic.TryParseAppleGainMap(Encoding.ASCII.GetBytes(
            "<HDRGainMap:HDRGainMapHeadroom>1.0</HDRGainMap:HDRGainMapHeadroom>"), out headroom, out version));
    }

    [Fact]
    public void DetectsAppleGainMapAuxType()
    {
        var bytes = Encoding.ASCII.GetBytes("xurn:com:apple:photo:2020:aux:hdrgainmap\0x");
        Assert.True(HdrHeic.HasAppleGainMapAuxType(bytes));
        Assert.False(HdrHeic.HasAppleGainMapAuxType(Encoding.ASCII.GetBytes("no aux")));
    }

    [Fact]
    public void PqAndHlgDecodingIsMonotonicAndReferenceWhiteMapsToWhite()
    {
        // PQ signal ~0.5807 is ~203 nits (BT.2408 reference white) → SDR white.
        Assert.InRange(HdrHeic.PqToLinearNits(0.5807), 195, 212);
        Assert.InRange(HdrHeic.SdrToneMap(HdrHeic.PqToLinearNits(0.5807)), 0.92, 0.93); // 203-nit reference white after highlight roll-off
        Assert.InRange(HdrHeic.SdrToneMap(HdrHeic.PqToLinearNits(1.0)), 0.99, 1.0);
        Assert.Equal(0, HdrHeic.PqToLinearNits(0));

        // HLG 75% signal is reference white → 1.0, 100% signal is above white (rolls off).
        Assert.InRange(HdrHeic.HlgToLinear(0.75), 0.999, 1.001);
        Assert.True(HdrHeic.HlgToLinear(1.0) > 1.0);
        Assert.Equal(0, HdrHeic.HlgToLinear(0));
        for (double v = 0.05; v <= 0.95; v += 0.1)
            Assert.True(HdrHeic.PqToLinearNits(v + 0.01) > HdrHeic.PqToLinearNits(v));
    }

    [Fact]
    public void PqRgbBufferIsToneMappedToSdr()
    {
        var rgb = new byte[]
        {
            0, 0, 0,
            148, 148, 148, // PQ ~0.58 → reference white
            255, 255, 255,
            200, 100, 50,
        };
        Assert.True(HdrHeic.IsHdrTransfer(HdrHeic.TransferPq));
        Assert.False(HdrHeic.IsHdrTransfer(2));
        var sdr = HdrHeic.ConvertToSdr(rgb, 4, 1, HdrHeic.TransferPq);
        Assert.NotSame(rgb, sdr);
        Assert.Equal(new byte[] { 0, 0, 0 }, sdr.Skip(0).Take(3).ToArray());
        Assert.InRange(sdr[3], 245, 255);
        Assert.Equal(sdr[3], sdr[4]);
        Assert.Equal(new byte[] { 255, 255, 255 }, sdr.Skip(6).Take(3).ToArray());
        Assert.True(sdr[9] > sdr[10] && sdr[10] > sdr[11]); // warm colour keeps channel order
    }

    [Fact]
    public void HlgBufferAndNonHdrBufferBehaviour()
    {
        var hlg = new byte[] { 191, 191, 191 }; // 0.75 signal → reference white
        var sdr = HdrHeic.ConvertToSdr(hlg, 1, 1, HdrHeic.TransferHlg);
        Assert.InRange(sdr[0], 240, 250); // 0.926 linear → ~246 sRGB
        Assert.Equal(sdr[0], sdr[1]);

        var plain = new byte[] { 10, 20, 30 };
        Assert.Same(plain, HdrHeic.ConvertToSdr(plain, 1, 1, 2)); // SDR transfer: untouched
    }
}
