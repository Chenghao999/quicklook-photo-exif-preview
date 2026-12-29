using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class MetadataExtrasTests
{
    private static string IptcGpsFixture() => TestFixtures.FixturePath("sample-iptc-gps.jpg");

    private static PhotoMetadata Read(string language)
    {
        return ExifReader.Read(IptcGpsFixture(), language == "zh-CN" ? UiLanguage.Chinese : UiLanguage.English);
    }

    [Fact]
    public void ReadsIptcFieldsInChinese()
    {
        var meta = Read("zh-CN");
        var iptc = Assert.Single(meta.Sections, s => s.Title == "IPTC");
        var items = iptc.Items.ToDictionary(i => i.Label, i => i.Value);
        Assert.Equal("Test Title", items["标题"]);
        Assert.Equal("Test Headline", items["提要"]);
        Assert.Equal("A test caption", items["说明"]);
        Assert.Equal("alpha, beta", items["关键词"]);
        Assert.Equal("Jane Doe", items["作者 / 署名"]);
        Assert.Equal("Photographer", items["作者头衔"]);
        Assert.Equal("Test Credit", items["鸣谢"]);
        Assert.Equal("Test Source", items["来源机构"]);
        Assert.Equal("(c) Jane", items["版权声明"]);
        Assert.Equal("2026-12-20", items["创作日期"]);
        Assert.Equal("China", items["国家"]);
        Assert.Equal("Henan", items["省/州"]);
        Assert.Equal("Luoyang", items["城市"]);
    }

    [Fact]
    public void ReadsIptcFieldsInEnglish()
    {
        var meta = Read("en");
        var iptc = Assert.Single(meta.Sections, s => s.Title == "IPTC");
        var items = iptc.Items.ToDictionary(i => i.Label, i => i.Value);
        Assert.Equal("Test Title", items["Title"]);
        Assert.Equal("A test caption", items["Caption"]);
        Assert.Equal("Jane Doe", items["By-line"]);
        Assert.Equal("Copyright notice", items.Keys.First(k => k == "Copyright notice"));
        Assert.Equal("Luoyang", items["City"]);
    }

    [Fact]
    public void ReadsGpsDirectionDestinationAndSpeedFields()
    {
        var meta = Read("en");
        var location = Assert.Single(meta.Sections, s => s.Title == "Location");
        var items = location.Items.ToDictionary(i => i.Label, i => i.Value);
        Assert.Equal("123.5° · Magnetic north", items["Image direction"]);
        Assert.Equal("34.576550° N", items["Destination latitude"]);
        Assert.Equal("112.451320° E", items["Destination longitude"]);
        Assert.Equal("45.25° · True north", items["Destination bearing"]);
        Assert.Equal("270.5° · Magnetic north", items["Track"]);
        Assert.Equal("36.5 km/h", items["Speed"]);

        var zh = Read("zh-CN");
        var zhLocation = Assert.Single(zh.Sections, s => s.Title == "位置");
        var zhItems = zhLocation.Items.ToDictionary(i => i.Label, i => i.Value);
        Assert.Equal("123.5° · 磁北", zhItems["拍摄方向"]);
        Assert.Equal("45.25° · 真北", zhItems["目标方位"]);
    }

    [Fact]
    public void SonyNumericLensIdTableMapsKnownIds()
    {
        string name;
        Assert.True(SonyLensIds.TryGetName(0, out name));
        Assert.Equal("Minolta AF 28-85mm F3.5-4.5 New", name);
        Assert.True(SonyLensIds.TryGetName(20, out name));
        Assert.Contains("135mm", name);
        Assert.False(SonyLensIds.TryGetName(65535, out name)); // E-mount / no numeric ID
        Assert.False(SonyLensIds.TryGetName(-1, out name));
        Assert.False(SonyLensIds.TryGetName(999999, out name));
    }
}
