using System.IO;
using System.Linq;
using System.Xml.Linq;
using MediaPreview.Core;
using Xunit;

namespace MediaPreview.Tests
{
    public class LocalizationTests
    {
        private static string ConfigPath(string plugin)
        {
            return Path.Combine(System.AppContext.BaseDirectory, plugin + ".Translations.config");
        }

        [Theory]
        [InlineData("VideoPro", "en", LocKeys.VideoTagline, "Video metadata preview and playback — coming soon")]
        [InlineData("VideoPro", "zh-CN", LocKeys.File, "文件")]
        [InlineData("VideoPro", "zh-TW", LocKeys.File, "檔案")]
        [InlineData("VideoPro", "de-DE", LocKeys.VideoTagline, "Video metadata preview and playback — coming soon")] // English fallback
        [InlineData("AudioPro", "zh-CN", LocKeys.AudioTagline, "音频元数据、标签与播放预览 — 即将推出")]
        [InlineData("AudioPro", "zh-TW", LocKeys.Placeholder, "開發中，功能即將加入")]
        public void Translations_resolve_with_language_fallback(string plugin, string locale, string key, string expected)
        {
            Assert.Equal(expected, TranslationLoader.Translate(locale, key, ConfigPath(plugin)));
        }

        [Theory]
        [InlineData("VideoPro")]
        [InlineData("AudioPro")]
        public void Every_quicklook_language_block_carries_every_key(string plugin)
        {
            XDocument document = XDocument.Load(ConfigPath(plugin));
            string[] keys = { LocKeys.VideoTagline, LocKeys.AudioTagline, LocKeys.File, LocKeys.Placeholder };
            var blocks = document.Root.Elements().ToList();
            Assert.Equal(29, blocks.Count);
            foreach (XElement block in blocks)
            {
                foreach (string key in keys)
                    Assert.False(string.IsNullOrWhiteSpace(block.Element(key)?.Value), block.Name + " " + key);
            }
        }

        [Fact]
        public void Language_detection_follows_windows_chinese_variants()
        {
            Assert.True(UiLanguageDetector.Detect("zh-CN", "en-US", 0x0804).IsSimplifiedChinese);
            Assert.True(UiLanguageDetector.Detect("en-US", "zh-TW", 0x0404).IsTraditionalChinese);
            Assert.False(UiLanguageDetector.Detect("en-US", "en-US", 0x0409).IsSimplifiedChinese);
        }
    }
}
