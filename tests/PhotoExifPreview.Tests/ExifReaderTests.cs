using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class ExifReaderTests
{
    private static PhotoMetadata ReadFixture()
    {
        return ExifReader.Read(TestFixtures.FixturePath("sample-exif.jpg"));
    }

    [Fact]
    public void ReadsKeyCameraFieldsFromExifJpeg()
    {
        var meta = ReadFixture();

        Assert.Null(meta.Error);
        Assert.Equal("Sony ILCE-7M5", meta.CameraDisplay);
        Assert.Equal("Sony", meta.Make);
        Assert.Equal("ILCE-7M5", meta.Model);
        Assert.Equal("FE 70-200mm F4 Macro G OSS II", meta.LensDisplay);
    }

    [Fact]
    public void FormatsShootingParameters()
    {
        var meta = ReadFixture();

        Assert.Equal("1/250 s", meta.Shutter);
        Assert.Equal("f/4", meta.Aperture);
        Assert.Equal("ISO 100", meta.Iso);
        Assert.Equal("200 mm", meta.Focal);
        Assert.Equal("200 mm", meta.Focal35);
        Assert.Equal("0 EV", meta.ExposureComp);
        Assert.Equal(640, meta.Width);
        Assert.Equal(480, meta.Height);
        Assert.StartsWith("2026-11-29 16:48:57", meta.DateTimeDisplay);
        Assert.Contains("UTC+08:00", meta.DateTimeDisplay);
        Assert.Equal("sRGB", meta.ColorSpace);
    }

    [Fact]
    public void BuildsCuratedSectionsWithLocalisedEnums()
    {
        var meta = ReadFixture();
        var shooting = Assert.Single(meta.Sections, s => s.Title == "拍摄参数");
        var values = shooting.Items.ToDictionary(i => i.Label, i => i.Value);

        Assert.Equal("1/250 s", values["快门速度"]);
        Assert.Equal("f/4", values["光圈"]);
        Assert.Equal("ISO 100", values["ISO"]);
        Assert.Equal("手动 (M)", values["曝光程序"]);
        Assert.Equal("手动曝光", values["曝光模式"]);
        Assert.Equal("多重测光（评价测光）", values["测光模式"]);
        Assert.Equal("关闭（未闪光）", values["闪光灯"]);
        Assert.Equal("自动白平衡", values["白平衡"]);

        var gear = Assert.Single(meta.Sections, s => s.Title == "器材");
        Assert.Contains(gear.Items, i => i.Label == "相机" && i.Value == "Sony ILCE-7M5");
        Assert.Contains(gear.Items, i => i.Label == "镜头" && i.Value == "FE 70-200mm F4 Macro G OSS II");
    }

    [Fact]
    public void IncludesAllRawTagDump()
    {
        var meta = ReadFixture();
        Assert.True(meta.AllTagCount > 20);
        Assert.NotEmpty(meta.AllSections);
        Assert.All(meta.AllSections, section => Assert.NotEmpty(section.Items));
    }

    [Fact]
    public void EmitsEnglishLabelsAndEnumsWhenEnglishIsRequested()
    {
        var meta = ExifReader.Read(TestFixtures.FixturePath("sample-exif.jpg"), UiLanguage.English);

        Assert.Null(meta.Error);
        Assert.Equal("Sony ILCE-7M5", meta.CameraDisplay);
        Assert.Equal("1/250 s", meta.Shutter);

        var shooting = Assert.Single(meta.Sections, s => s.Title == "Shooting");
        var values = shooting.Items.ToDictionary(i => i.Label, i => i.Value);
        Assert.Equal("1/250 s", values["Shutter speed"]);
        Assert.Equal("f/4", values["Aperture"]);
        Assert.Equal("ISO 100", values["ISO"]);
        Assert.Equal("0 EV", values["Exposure compensation"]);
        Assert.Equal("Manual (M)", values["Exposure program"]);
        Assert.Equal("Manual exposure", values["Exposure mode"]);
        Assert.Equal("Multi-segment / evaluative", values["Metering mode"]);
        Assert.Equal("Off, did not fire", values["Flash"]);
        Assert.Equal("Auto white balance", values["White balance"]);
        Assert.Equal("200 mm", values["Focal length"]);

        var gear = Assert.Single(meta.Sections, s => s.Title == "Gear");
        Assert.Contains(gear.Items, i => i.Label == "Camera" && i.Value == "Sony ILCE-7M5");
        Assert.Contains(gear.Items, i => i.Label == "Lens" && i.Value == "FE 70-200mm F4 Macro G OSS II");
        Assert.Contains(meta.Sections, s => s.Title == "Image & file");
        Assert.Contains(meta.Sections, s => s.Title == "Time");
        Assert.DoesNotContain(meta.Sections, s => s.Title == "拍摄参数");
    }

    [Fact]
    public void ResolvesGpsCoordinatesToEnglishPlaceNames()
    {
        byte[] file = TestFixtures.BuildTiffWithGps(30.2741, 120.1551); // Hangzhou
        string path = Path.Combine(Path.GetTempPath(), "photoexif-gps-" + Guid.NewGuid() + ".tif");
        File.WriteAllBytes(path, file);
        try
        {
            var meta = ExifReader.Read(path, UiLanguage.English);

            Assert.Null(meta.Error);
            Assert.True(meta.HasGps);
            Assert.Equal(30.2741, meta.Latitude.Value, 3);
            Assert.Equal(120.1551, meta.Longitude.Value, 3);
            Assert.Equal("China", meta.Country);
            Assert.Equal("Zhejiang", meta.Region);
            Assert.Equal("Hangzhou", meta.City);
            Assert.Equal("Mishixiang", meta.Suburb);
            Assert.True(meta.HasPlace);

            var location = Assert.Single(meta.Sections, s => s.Title == "Location");
            Assert.Contains(location.Items, i => i.Label == "Country" && i.Value == "China");
            Assert.Contains(location.Items, i => i.Label == "Region" && i.Value == "Zhejiang");
            Assert.Contains(location.Items, i => i.Label == "City" && i.Value == "Hangzhou");
            Assert.Contains(location.Items, i => i.Label == "Suburb" && i.Value == "Mishixiang");
            Assert.Contains(location.Items, i => i.Label == "Latitude");
            Assert.Contains(location.Items, i => i.Label == "Longitude");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ResolvesGpsCoordinatesToChinesePlaceNamesInChineseUi()
    {
        byte[] file = TestFixtures.BuildTiffWithGps(30.2741, 120.1551); // Hangzhou
        string path = Path.Combine(Path.GetTempPath(), "photoexif-gps-zh-" + Guid.NewGuid() + ".tif");
        File.WriteAllBytes(path, file);
        try
        {
            var meta = ExifReader.Read(path); // default UI language is Simplified Chinese
            Assert.Null(meta.Error);
            Assert.Equal("中国", meta.Country);
            Assert.Equal("浙江省", meta.Region);
            Assert.Equal("杭州市", meta.City);
            Assert.Equal("米市巷街道", meta.Suburb);

            var location = Assert.Single(meta.Sections, s => s.Title == "位置");
            Assert.Contains(location.Items, i => i.Label == "国家" && i.Value == "中国");
            Assert.Contains(location.Items, i => i.Label == "省/州" && i.Value == "浙江省");
            Assert.Contains(location.Items, i => i.Label == "城市" && i.Value == "杭州市");
            Assert.Contains(location.Items, i => i.Label == "区 / 街道" && i.Value == "米市巷街道");
        }
        finally
        {
            File.Delete(path);
        }

        byte[] taipei = TestFixtures.BuildTiffWithGps(25.0330, 121.5654);
        string taipeiPath = Path.Combine(Path.GetTempPath(), "photoexif-gps-tw-" + Guid.NewGuid() + ".tif");
        File.WriteAllBytes(taipeiPath, taipei);
        try
        {
            var zhTw = ExifReader.Read(taipeiPath, UiLanguage.ChineseTraditional);
            Assert.Equal("中國", zhTw.Country);
            Assert.Equal("台灣省", zhTw.Region);
            var location = Assert.Single(zhTw.Sections, s => s.Title == "位置");
            Assert.Contains(location.Items, i => i.Label == "國家" && i.Value == "中國");
            Assert.Contains(location.Items, i => i.Label == "省/州" && i.Value == "台灣省");
        }
        finally
        {
            File.Delete(taipeiPath);
        }
    }

    [Fact]
    public void LocalisesCountryAndRegionOnlyForOtherCountriesInChineseUi()
    {
        byte[] file = TestFixtures.BuildTiffWithGps(-33.8688, 151.2093); // Sydney, southern / eastern hemisphere
        string path = Path.Combine(Path.GetTempPath(), "photoexif-gps-" + Guid.NewGuid() + ".tif");
        File.WriteAllBytes(path, file);
        try
        {
            var zhTw = ExifReader.Read(path, UiLanguage.ChineseTraditional);
            Assert.Equal(-33.8688, zhTw.Latitude.Value, 3);
            Assert.Equal(151.2093, zhTw.Longitude.Value, 3);
            Assert.Equal("澳大利亞", zhTw.Country);
            Assert.Equal("新南威爾士州", zhTw.Region);
            Assert.Equal("Sydney", zhTw.City); // city and suburb stay English
            Assert.Equal("Sydney Central Business District", zhTw.Suburb);
            var locationZhTw = Assert.Single(zhTw.Sections, s => s.Title == "位置");
            Assert.Contains(locationZhTw.Items, i => i.Label == "國家" && i.Value == "澳大利亞");
            Assert.Contains(locationZhTw.Items, i => i.Label == "省/州" && i.Value == "新南威爾士州");
            Assert.Contains(locationZhTw.Items, i => i.Label == "城市" && i.Value == "Sydney");
            Assert.Contains(locationZhTw.Items, i => i.Label == "區 / 街道" && i.Value == "Sydney Central Business District");

            var en = ExifReader.Read(path, UiLanguage.English);
            var locationEn = Assert.Single(en.Sections, s => s.Title == "Location");
            Assert.Contains(locationEn.Items, i => i.Label == "Country" && i.Value == "Australia");
            Assert.Contains(locationEn.Items, i => i.Label == "Region" && i.Value == "New South Wales");
            Assert.Contains(locationEn.Items, i => i.Label == "City" && i.Value == "Sydney");
            Assert.Contains(locationEn.Items, i => i.Label == "Suburb" && i.Value == "Sydney Central Business District");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadsLensAndEnumsStoredInIfd0LikeCanon7DJpegs()
    {
        // Canon EOS 7D in-camera JPEGs (e.g. IMG_0107.JPG) put LensModel / BodySerialNumber /
        // ExposureMode / CustomRendered in IFD0 instead of the Exif IFD; older ones (IMG_0069.JPG)
        // use the Exif IFD. Both layouts must show the lens and the shooting enums.
        byte[] file = TestFixtures.BuildTiffWithLensInIfd0("EF24-105mm f/4L IS USM", exposureMode: 1,
            bodySerialNumber: "3181207666");
        string path = Path.Combine(Path.GetTempPath(), "photoexif-ifd0-lens-" + Guid.NewGuid() + ".tif");
        File.WriteAllBytes(path, file);
        try
        {
            var meta = ExifReader.Read(path);

            Assert.Null(meta.Error);
            Assert.Equal("Canon EOS 7D", meta.CameraDisplay);
            Assert.Equal("EF24-105mm f/4L IS USM", meta.LensDisplay);
            Assert.Equal("1/6400 s", meta.Shutter);
            Assert.Equal("f/4", meta.Aperture);
            Assert.Equal("ISO 1250", meta.Iso);

            var gear = Assert.Single(meta.Sections, s => s.Title == "器材");
            Assert.Contains(gear.Items, i => i.Label == "镜头" && i.Value == "EF24-105mm f/4L IS USM");
            Assert.Contains(gear.Items, i => i.Label == "机身序列号" && i.Value == "3181207666");

            var shooting = Assert.Single(meta.Sections, s => s.Title == "拍摄参数");
            var values = shooting.Items.ToDictionary(i => i.Label, i => i.Value);
            Assert.Equal("手动曝光", values["曝光模式"]);
            Assert.Equal("正常处理", values["自定义处理"]);
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void Derives35mmEquivalentFromFocalPlaneWhenTagIsMissing()
    {
        // Canon EOS 7D (APS-C 1.6×) writes FocalPlaneXResolution 5715.545755 px/inch, 5184 × 3456,
        // but no FocalLengthIn35mmFormat (0xA405): 24 mm → 38 mm equivalent, 28 mm → 44 mm.
        byte[] file = TestFixtures.BuildTiffWithFocalPlane(24, 5715546, 1000, 5184, 3456, 2);
        string path = Path.Combine(Path.GetTempPath(), "photoexif-focalplane-" + Guid.NewGuid() + ".tif");
        File.WriteAllBytes(path, file);
        try
        {
            var meta = ExifReader.Read(path);

            Assert.Null(meta.Error);
            Assert.Equal("24 mm", meta.Focal);
            Assert.Equal("38 mm", meta.Focal35);

            byte[] file28 = TestFixtures.BuildTiffWithFocalPlane(28, 5715546, 1000, 5184, 3456, 2);
            File.WriteAllBytes(path, file28);
            var meta28 = ExifReader.Read(path);
            Assert.Equal("28 mm", meta28.Focal);
            Assert.Equal("44 mm", meta28.Focal35);
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void FullFrameFocalPlaneGivesSameEquivalent()
    {
        // Canon EOS R6 Mark III: 4922.206506 px/inch, 6960 × 4640 → ~35.9 mm wide, ≈ 1.0×: 24 mm → 24 mm.
        byte[] file = TestFixtures.BuildTiffWithFocalPlane(24, 4922207, 1000, 6960, 4640, 2);
        string path = Path.Combine(Path.GetTempPath(), "photoexif-focalplane-" + Guid.NewGuid() + ".tif");
        File.WriteAllBytes(path, file);
        try
        {
            var meta = ExifReader.Read(path);
            Assert.Null(meta.Error);
            Assert.Equal("24 mm", meta.Focal);
            Assert.Equal("24 mm", meta.Focal35);
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void FormatsLensSpecificationRationalsLikeTheCamera()
    {
        // Apple iPhone 17 Pro Max: 1551800/699009-1081/64mm f/1.78-2.8 (raw fractions in EXIF).
        byte[] iphone = TestFixtures.BuildTiffWithLensInIfd0("iPhone 17 Pro Max back triple camera 6.765mm f/1.78", 0,
            "serial", new uint[] { 1551800, 1081, 89, 224 }, new uint[] { 699009, 64, 50, 80 });
        string path = Path.Combine(Path.GetTempPath(), "photoexif-lensspec-" + Guid.NewGuid() + ".tif");
        File.WriteAllBytes(path, iphone);
        try
        {
            var meta = ExifReader.Read(path);
            Assert.Null(meta.Error);
            var gear = Assert.Single(meta.Sections, s => s.Title == "器材");
            Assert.Contains(gear.Items, i => i.Label == "镜头规格" && i.Value == "2.22-16.89mm f/1.78-2.8");

            // Canon EOS 7D: 24-105mm with aperture 0 (unknown) → aperture part omitted.
            File.WriteAllBytes(path, TestFixtures.BuildTiffWithLensInIfd0("EF24-105mm f/4L IS USM", 0, "serial",
                new uint[] { 24, 105, 0, 0 }, new uint[] { 1, 1, 1, 1 }));
            var meta7d = ExifReader.Read(path);
            var gear7d = Assert.Single(meta7d.Sections, s => s.Title == "器材");
            Assert.Contains(gear7d.Items, i => i.Label == "镜头规格" && i.Value == "24-105mm");

            // Prime lens: equal min/max focal and aperture collapse to "70mm f/4".
            File.WriteAllBytes(path, TestFixtures.BuildTiffWithLensInIfd0("FE 70-200mm", 0, "serial",
                new uint[] { 70, 70, 4, 4 }, new uint[] { 1, 1, 1, 1 }));
            var metaPrime = ExifReader.Read(path);
            var gearPrime = Assert.Single(metaPrime.Sections, s => s.Title == "器材");
            Assert.Contains(gearPrime.Items, i => i.Label == "镜头规格" && i.Value == "70mm f/4");
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [Fact]
    public void MissingOrUnreadableFileDoesNotThrow()
    {
        var meta = ExifReader.Read(Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid() + ".jpg"));
        Assert.NotNull(meta);
        Assert.NotNull(meta.Error);
    }

    [Fact]
    public void ImageWithoutExifHasDimensionsButNoShootingData()
    {
        var meta = ExifReader.Read(TestFixtures.FixturePath("small.jpg"));
        Assert.Null(meta.Error);
        Assert.Equal(160, meta.Width);
        Assert.Equal(120, meta.Height);
        Assert.False(meta.HasShootingData);
        Assert.DoesNotContain(meta.Sections, s => s.Title == "拍摄参数");
    }
}
