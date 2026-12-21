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
