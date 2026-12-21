using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class UiLanguageTests
{
    // ---- signal 1: CurrentUICulture ------------------------------------------------------

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("zh-SG")]
    [InlineData("zh-Hans")]
    [InlineData("zh-Hans-CN")]
    [InlineData("zh-Hans-SG")]
    [InlineData("zh")]
    [InlineData("zh-CHS")]
    public void CurrentUICultureSimplified_ReturnsSimplified(string name)
    {
        Assert.Equal(UiLanguage.Chinese, UiLanguageDetector.Detect(name, null, null));
        Assert.Equal(UiLanguage.Chinese, UiLanguageDetector.Detect(name, "en-US", 0x0409));
    }

    [Theory]
    [InlineData("zh-TW")]
    [InlineData("zh-HK")]
    [InlineData("zh-MO")]
    [InlineData("zh-Hant")]
    [InlineData("zh-Hant-TW")]
    [InlineData("zh-Hant-HK")]
    [InlineData("zh-CHT")]
    public void CurrentUICultureTraditional_ReturnsTraditional(string name)
    {
        Assert.Equal(UiLanguage.ChineseTraditional, UiLanguageDetector.Detect(name, null, null));
        Assert.Equal(UiLanguage.ChineseTraditional, UiLanguageDetector.Detect(name, "zh-CN", 0x0804));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("en-GB")]
    [InlineData("ja-JP")]
    [InlineData("de-DE")]
    [InlineData("ru-RU")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    public void NonChineseSignals_ReturnEnglish(string name)
    {
        Assert.Equal(UiLanguage.English, UiLanguageDetector.Detect(name, name, 0x0409));
        Assert.Equal(UiLanguage.English, UiLanguageDetector.Detect(name, null, null));
    }

    // ---- signal 2: InstalledUICulture -----------------------------------------------------

    [Theory]
    [InlineData("zh-CN", UiLanguage.Chinese)]
    [InlineData("zh-SG", UiLanguage.Chinese)]
    [InlineData("zh-TW", UiLanguage.ChineseTraditional)]
    [InlineData("zh-HK", UiLanguage.ChineseTraditional)]
    [InlineData("zh-Hant-TW", UiLanguage.ChineseTraditional)]
    public void InstalledUICultureChinese_OverridesEnglishCurrentUICulture(string installed, UiLanguage expected)
    {
        // Chinese Windows installed as Chinese, but the thread reports en-US (the reported bug).
        Assert.Equal(expected, UiLanguageDetector.Detect("en-US", installed, 0x0409));
        Assert.Equal(expected, UiLanguageDetector.Detect(null, installed, null));
        Assert.Equal(expected, UiLanguageDetector.Detect("", installed, null));
    }

    [Fact]
    public void InvariantCurrentUICultureName_FallsThroughToInstalledUICulture()
    {
        // CultureInfo.InvariantCulture.Name is the empty string.
        Assert.Equal(UiLanguage.Chinese, UiLanguageDetector.Detect(string.Empty, "zh-CN", null));
        Assert.Equal(UiLanguage.ChineseTraditional, UiLanguageDetector.Detect(string.Empty, "zh-TW", null));
        Assert.Equal(UiLanguage.English, UiLanguageDetector.Detect(string.Empty, "en-US", 0x0409));
    }

    // ---- signal 3: Win32 GetUserDefaultUILanguage LANGID ----------------------------------

    [Theory]
    [InlineData(0x0804, UiLanguage.Chinese)]               // zh-CN
    [InlineData(0x1004, UiLanguage.Chinese)]               // zh-SG
    [InlineData(0x0404, UiLanguage.ChineseTraditional)]    // zh-TW
    [InlineData(0x0C04, UiLanguage.ChineseTraditional)]    // zh-HK
    [InlineData(0x1404, UiLanguage.ChineseTraditional)]    // zh-MO
    public void ChineseUserDefaultUILanguageId_OverridesEnglishCultures(int langId, UiLanguage expected)
    {
        Assert.Equal(expected, UiLanguageDetector.Detect("en-US", "en-US", langId));
        Assert.Equal(expected, UiLanguageDetector.Detect(null, null, langId));
        Assert.Equal(expected, UiLanguageDetector.Detect("", "", langId));
    }

    [Theory]
    [InlineData(0x0409)] // en-US
    [InlineData(0x0809)] // en-GB
    [InlineData(0x0411)] // ja-JP
    [InlineData(0x0407)] // de-DE
    [InlineData(0x0000)]
    [InlineData(-1)]
    [InlineData(0x10000)]
    public void NonChineseOrInvalidLangId_ReturnsEnglish(int langId)
    {
        Assert.Equal(UiLanguage.English, UiLanguageDetector.Detect("en-US", "en-US", langId));
    }

    [Fact]
    public void MissingLangId_FallsBackToEnglish()
    {
        Assert.Equal(UiLanguage.English, UiLanguageDetector.Detect("en-US", "en-US", null));
    }

    [Fact]
    public void ChineseLangId_IsDetectedRegardlessOfSublanguageBits()
    {
        // Primary language id is the low 10 bits; every Chinese sublanguage must match.
        for (int sub = 0; sub < 0x40; sub++)
        {
            int langId = (sub << 10) | 0x04;
            if (langId > 0xFFFF)
                break;
            Assert.True(UiLanguageDetector.IsChineseLangId(langId), $"LANGID 0x{langId:X4} should be Chinese");
            bool traditional = sub == 0x01 || sub == 0x03 || sub == 0x05;
            Assert.Equal(traditional, UiLanguageDetector.IsTraditionalChineseLangId(langId));
        }

        Assert.False(UiLanguageDetector.IsChineseLangId(0x0409));
        Assert.False(UiLanguageDetector.IsChineseLangId(0x0411));
        Assert.False(UiLanguageDetector.IsTraditionalChineseLangId(0x0804));
        Assert.False(UiLanguageDetector.IsTraditionalChineseLangId(0x0409));
    }

    // ---- helpers --------------------------------------------------------------------------

    [Theory]
    [InlineData("zh", true)]
    [InlineData("zh-CN", true)]
    [InlineData("zh-Hant-TW", true)]
    [InlineData("zh-CHS", true)] // legacy name still resolves to "zh"
    [InlineData("en-US", false)]
    [InlineData("ja-JP", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsChineseCulture_ClassifiesNames(string name, bool expected)
    {
        Assert.Equal(expected, UiLanguageDetector.IsChineseCulture(name));
    }

    [Fact]
    public void IsChineseCulture_MalformedNameDoesNotThrow()
    {
        Assert.False(UiLanguageDetector.IsChineseCulture("not a culture name!!"));
        Assert.True(UiLanguageDetector.IsChineseCulture("zh-what-ever"));
    }
}
