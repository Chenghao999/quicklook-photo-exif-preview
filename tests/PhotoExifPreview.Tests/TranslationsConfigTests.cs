using System.Reflection;
using System.Xml.Linq;
using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class TranslationsConfigTests
{
    private static readonly string[] ExpectedLanguages =
    {
        "ar", "ca", "de", "el", "en", "es", "fr", "he", "hi", "hu-HU", "id-ID", "it", "ja", "ko",
        "mr", "nb-NO", "nl-NL", "pl", "pt-BR", "pt-PT", "ro", "ru-RU", "sk", "sv", "tr-TR", "uk-UA",
        "vi", "zh-CN", "zh-TW",
    };

    private static string ConfigPath()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Translations.config");
        Assert.True(File.Exists(path), "Translations.config should be copied to the test output: " + path);
        return path;
    }

    private static string[] AllKeys()
    {
        return typeof(LocKeys).GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue())
            .ToArray();
    }

    [Fact]
    public void ConfigHasSame29LanguageBlocksAsQuickLook()
    {
        var root = XDocument.Load(ConfigPath()).Root;
        Assert.NotNull(root);
        Assert.Equal("Translations", root.Name.LocalName);
        var languages = root.Elements().Select(e => e.Name.LocalName).ToArray();
        Assert.Equal(ExpectedLanguages.OrderBy(x => x, StringComparer.Ordinal),
            languages.OrderBy(x => x, StringComparer.Ordinal));
        Assert.All(root.Elements(), block => Assert.NotEmpty(block.Elements()));
    }

    [Fact]
    public void EveryKeyExistsAndIsNonEmptyInEveryLanguageBlock()
    {
        var keys = AllKeys();
        Assert.True(keys.Length >= 250, "expected the full key catalog, got " + keys.Length);
        var root = XDocument.Load(ConfigPath()).Root;
        foreach (var block in root.Elements())
        {
            var present = block.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (var key in keys)
            {
                Assert.True(present.ContainsKey(key), $"{block.Name.LocalName}: missing key {key}");
                Assert.False(string.IsNullOrWhiteSpace(present[key]), $"{block.Name.LocalName}: empty value for {key}");
            }
            Assert.Equal(keys.Length, present.Count);
        }
    }

    [Fact]
    public void EveryNonSourceLanguageBlockIsActuallyTranslated()
    {
        var root = XDocument.Load(ConfigPath()).Root;
        var en = root.Element("en").Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
        foreach (var block in root.Elements())
        {
            string lang = block.Name.LocalName;
            if (lang == "en") continue;
            int translated = block.Elements().Count(e => e.Value != en[e.Name.LocalName]);
            Assert.True(translated > 200, $"{lang}: only {translated} of {en.Count} keys differ from English (placeholder block?)");
        }
    }

    [Fact]
    public void ChineseAndEnglishSourceTranslationsAreDistinctAndTraditionalUsesTraditionalWording()
    {
        Assert.Equal("快门速度", TranslationLoader.Translate("zh-CN", LocKeys.T0011, ConfigPath()));
        Assert.Equal("快門速度", TranslationLoader.Translate("zh-TW", LocKeys.T0011, ConfigPath()));
        Assert.Equal("Shutter speed", TranslationLoader.Translate("en", LocKeys.T0011, ConfigPath()));
        Assert.Equal("拍攝參數", TranslationLoader.Translate("zh-TW", LocKeys.T0010, ConfigPath()));
    }

    [Fact]
    public void UnknownLocaleFallsBackToEnglishAndParentLocaleResolves()
    {
        // Same fallback order as QuickLook's TranslationHelper: exact → parent → en → key.
        string en = TranslationLoader.Translate("en", LocKeys.T0011, ConfigPath());
        Assert.Equal(en, TranslationLoader.Translate("xx-YY", LocKeys.T0011, ConfigPath()));
        string ja = TranslationLoader.Translate("ja", LocKeys.T0011, ConfigPath());
        Assert.NotEqual(en, ja); // "ja" block is machine-translated
        Assert.Equal(ja, TranslationLoader.Translate("ja-JP", LocKeys.T0011, ConfigPath())); // parent "ja" block
        Assert.Equal("T9999", TranslationLoader.Translate("en", "T9999", ConfigPath()));
    }

    [Fact]
    public void UiLanguageGetUsesInjectedLocalizerForAnyLocale()
    {
        var ja = UiLanguage.Create("ja-JP", id => id == LocKeys.T0011 ? "シャッタースピード" : id);
        Assert.Equal("ja-JP", ja.Locale);
        Assert.False(ja.IsSimplifiedChinese);
        Assert.False(ja.IsTraditionalChinese);
        Assert.Equal("シャッタースピード", ja.Get(LocKeys.T0011));

        var zh = UiLanguage.Chinese;
        Assert.True(zh.IsSimplifiedChinese);
        Assert.True(UiLanguage.ChineseTraditional.IsTraditionalChinese);
        Assert.Equal("zh-CN", zh.Locale);
    }
}
