using System.IO;
using MediaPreview.Core;
using Xunit;

namespace MediaPreview.Tests
{
    public class MediaFormatsTests
    {
        [Theory]
        [InlineData(@"C:\photos\clip.MP4", MediaKind.Video)]
        [InlineData("/home/user/clip.mov", MediaKind.Video)]
        [InlineData(@"D:\shoot\A001.MKV", MediaKind.Video)]
        [InlineData(@"D:\shoot\clip.insv", MediaKind.Video)]
        [InlineData(@"D:\shoot\clip.qt", MediaKind.Video)]
        [InlineData(@"D:\shoot\clip.webm", MediaKind.Video)]
        [InlineData(@"D:\shoot\clip.m2ts", MediaKind.Video)]
        [InlineData(@"D:\shoot\clip.mxf", MediaKind.Video)]
        [InlineData(@"C:\music\song.mp3", MediaKind.Audio)]
        [InlineData(@"C:\music\song.FLAC", MediaKind.Audio)]
        [InlineData(@"C:\music\song.m4a", MediaKind.Audio)]
        [InlineData(@"C:\music\song.opus", MediaKind.Audio)]
        [InlineData(@"C:\music\song.dts", MediaKind.Audio)]
        [InlineData(@"C:\music\track.mod", MediaKind.Audio)]
        [InlineData(@"C:\music\track.xm", MediaKind.Audio)]
        [InlineData(@"C:\photos\IMG_0001.JPG", MediaKind.Unknown)]
        [InlineData(@"C:\photos\DSC0001.ARW", MediaKind.Unknown)]
        [InlineData(@"C:\photos\clip.lrv", MediaKind.Unknown)]   // 360° proxy stays with Photo Pro
        public void Classify_reads_the_extension(string path, MediaKind expected)
        {
            Assert.Equal(expected, MediaFormats.Classify(path));
        }

        [Fact]
        public void Empty_and_missing_paths_are_unknown()
        {
            Assert.Equal(MediaKind.Unknown, MediaFormats.Classify(null));
            Assert.Equal(MediaKind.Unknown, MediaFormats.Classify(""));
            Assert.Equal(MediaKind.Unknown, MediaFormats.Classify("clip"));
        }

        [Fact]
        public void CanHandle_requires_a_file_of_the_matching_kind()
        {
            string folder = Path.Combine(Path.GetTempPath(), "lumen-media-tests-dir.mp4");
            Directory.CreateDirectory(folder);
            try
            {
                Assert.False(MediaFormats.CanHandle(folder, MediaKind.Video));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
            Assert.True(MediaFormats.CanHandle(@"C:\clip.mp4", MediaKind.Video));
            Assert.False(MediaFormats.CanHandle(@"C:\clip.mp4", MediaKind.Audio));
            Assert.False(MediaFormats.CanHandle(@"C:\song.mp3", MediaKind.Video));
            Assert.True(MediaFormats.CanHandle(@"C:\song.mp3", MediaKind.Audio));
            Assert.False(MediaFormats.CanHandle(@"C:\photo.jpg", MediaKind.Video));
        }

        [Fact]
        public void TypeScript_sources_are_not_claimed_as_mpeg_transport_streams()
        {
            string folder = Path.Combine(Path.GetTempPath(), "lumen-media-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string script = Path.Combine(folder, "index.ts");
                File.WriteAllText(script, "export const answer: number = 42;\n");
                Assert.Equal(MediaKind.Video, MediaFormats.Classify(script));
                Assert.False(MediaFormats.CanHandle(script, MediaKind.Video));

                string stream = Path.Combine(folder, "clip.ts");
                byte[] packets = new byte[512];
                packets[0] = 0x47;
                packets[188] = 0x47;
                packets[376] = 0x47;
                File.WriteAllBytes(stream, packets);
                Assert.True(MediaFormats.CanHandle(stream, MediaKind.Video));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void Video_and_audio_extension_sets_do_not_overlap()
        {
            foreach (string extension in MediaFormats.Extensions(MediaKind.Video))
                Assert.False(MediaFormats.Extensions(MediaKind.Audio).Contains(extension), extension);
        }
    }
}
