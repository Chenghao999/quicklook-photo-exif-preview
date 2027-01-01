using System;
using System.IO;
using MediaPreview.Core;
using Xunit;

namespace MediaPreview.Tests
{
    public class LyricsSidecarTests
    {
        [Fact]
        public void Parses_and_tracks_lrc_lines()
        {
            var lines = LyricsSidecar.Parse("[ti:Song]\n[ar:Artist]\n[00:01.50]First line\n[00:05.00][01:10.25]Chorus\nplain text\n");
            Assert.Equal(3, lines.Count);
            Assert.Equal(TimeSpan.FromMilliseconds(1500), lines[0].Time);
            Assert.Equal("First line", lines[0].Text);
            Assert.Equal("Chorus", lines[1].Text);
            Assert.Equal(TimeSpan.FromMilliseconds(70250), lines[2].Time);
            Assert.Equal(-1, LyricsSidecar.ActiveLine(lines, TimeSpan.FromSeconds(0.5)));
            Assert.Equal(0, LyricsSidecar.ActiveLine(lines, TimeSpan.FromSeconds(2)));
            Assert.Equal(1, LyricsSidecar.ActiveLine(lines, TimeSpan.FromSeconds(20)));
            var plain = LyricsSidecar.Parse("line one\nline two\n");
            Assert.Equal(2, plain.Count);
        }

        [Fact]
        public void Discovers_same_name_and_language_lrc_files()
        {
            string folder = Path.Combine(Path.GetTempPath(), "lumen-lyrics-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string audio = Path.Combine(folder, "song.flac");
                File.WriteAllBytes(audio, new byte[] { 0 });
                File.WriteAllText(Path.Combine(folder, "song.lrc"), "[00:01.00]hi\n");
                File.WriteAllText(Path.Combine(folder, "song.zh.lrc"), "[00:01.00]你好\n");
                File.WriteAllText(Path.Combine(folder, "song2.lrc"), "[00:01.00]other\n");
                var found = LyricsSidecar.Discover(audio);
                Assert.Equal(2, found.Count);
                Assert.Equal("song.zh.lrc", Path.GetFileName(LyricsSidecar.Preferred(found, UiLanguage.Create("zh-CN", k => k)).Path));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
