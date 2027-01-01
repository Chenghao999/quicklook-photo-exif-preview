using System;
using System.IO;
using MediaPreview.Core;
using Xunit;

namespace MediaPreview.Tests
{
    public class SubtitleSidecarTests
    {
        [Fact]
        public void Discovers_same_name_and_language_suffixed_subtitles()
        {
            string folder = Path.Combine(Path.GetTempPath(), "lumen-sub-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string video = Path.Combine(folder, "clip.mp4");
                File.WriteAllBytes(video, new byte[] { 0 });
                File.WriteAllText(Path.Combine(folder, "clip.srt"), "1\n00:00:01,000 --> 00:00:02,000\nHello\n");
                File.WriteAllText(Path.Combine(folder, "clip.zh.srt"), "1\n00:00:01,000 --> 00:00:02,000\n你好\n");
                File.WriteAllText(Path.Combine(folder, "clip.en.ass"), "[Events]\nDialogue: 0,0:00:01.00,0:00:02.00,Default,,0,0,0,,Hi\n");
                File.WriteAllText(Path.Combine(folder, "clip.vtt"), "WEBVTT\n\n00:01.000 --> 00:02.000\nHello VTT\n");
                File.WriteAllText(Path.Combine(folder, "clip2.srt"), "1\n00:00:01,000 --> 00:00:02,000\nOther video\n");

                var found = SubtitleSidecar.Discover(video);
                Assert.Equal(4, found.Count);
                string[] names = new string[found.Count];
                for (int i = 0; i < found.Count; i++)
                    names[i] = Path.GetFileName(found[i].Path);
                Assert.Contains("clip.srt", names);
                Assert.Contains("clip.zh.srt", names);
                Assert.Contains("clip.en.ass", names);
                Assert.Contains("clip.vtt", names);
                Assert.DoesNotContain("clip2.srt", names);
                bool zhFound = false;
                foreach (var file in found)
                    if (Path.GetFileName(file.Path) == "clip.zh.srt")
                        zhFound = file.LanguageName == "中文" && file.LanguageCode == "zh";
                Assert.True(zhFound);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void Preferred_picks_the_language_matching_the_ui()
        {
            var files = new[]
            {
                new SubtitleFile("clip.en.srt", "en", "English"),
                new SubtitleFile("clip.zh.srt", "zh", "中文"),
                new SubtitleFile("clip.zh-tw.srt", "zh-tw", "繁體中文"),
            };
            Assert.Equal("clip.zh-tw.srt", SubtitleSidecar.Preferred(files, UiLanguage.Create("zh-TW", k => k)).Path);
            Assert.Equal("clip.zh.srt", SubtitleSidecar.Preferred(files, UiLanguage.Create("zh-CN", k => k)).Path);
            Assert.Equal("clip.en.srt", SubtitleSidecar.Preferred(files, UiLanguage.Create("en-US", k => k)).Path);
        }

        [Fact]
        public void Parses_srt_vtt_and_ass_cues()
        {
            var srt = SubtitleSidecar.Parse("1\n00:00:01,000 --> 00:00:03,500\n<i>Hello</i>\nworld\n\n2\n00:00:04,000 --> 00:00:05,000\nBye\n", ".srt");
            Assert.Equal(2, srt.Count);
            Assert.Equal(TimeSpan.FromSeconds(1), srt[0].Start);
            Assert.Equal(TimeSpan.FromSeconds(3.5), srt[0].End);
            Assert.Equal("Hello\nworld", srt[0].Text);
            Assert.Equal("Hello\nworld", SubtitleSidecar.CueTextAt(srt, TimeSpan.FromSeconds(2)));
            Assert.Equal("Bye", SubtitleSidecar.CueTextAt(srt, TimeSpan.FromSeconds(4.5)));
            Assert.Equal(string.Empty, SubtitleSidecar.CueTextAt(srt, TimeSpan.FromSeconds(6)));

            var vtt = SubtitleSidecar.Parse("WEBVTT\n\n00:01.000 --> 00:02.000\nHello VTT\n", ".vtt");
            Assert.Single(vtt);
            Assert.Equal("Hello VTT", vtt[0].Text);

            var ass = SubtitleSidecar.Parse("[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\nDialogue: 0,0:00:01.00,0:00:02.50,Default,,0,0,0,,{\\an8}Hi\\Nthere\n", ".ass");
            Assert.Single(ass);
            Assert.Equal("Hi\nthere", ass[0].Text);
            Assert.Equal(TimeSpan.FromMilliseconds(2500), ass[0].End);
        }
    }
}
