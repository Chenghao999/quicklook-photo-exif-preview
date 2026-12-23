using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class CachingTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("photoexif-cache-tests-").FullName;

    public void Dispose()
    {
        PreviewCache.Shared.Clear();
        try { Directory.Delete(_dir, true); } catch { }
    }

    private string WriteTemp(string name, byte[] data)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    private static PreviewResult Result(byte[] jpegBytes = null, byte[] rgb = null, string label = null)
    {
        return new PreviewResult
        {
            FilePath = "x",
            Kind = PhotoKind.Raw,
            Source = PreviewSourceKind.EmbeddedJpeg,
            SourceLabel = label ?? "label",
            PixelWidth = 640,
            PixelHeight = 480,
            JpegBytes = jpegBytes,
            RgbPixels = rgb,
            Metadata = new PhotoMetadata { FileName = "x.cr2", CameraDisplay = "Canon EOS 7D" },
        };
    }

    // ---- in-memory LRU --------------------------------------------------------------------

    [Fact]
    public void MemoryCacheReturnsStoredResultAndSeparatesLanguages()
    {
        var path = WriteTemp("a.cr2", new byte[16]);
        var cache = new PreviewCache(4, 1024 * 1024);
        var zh = Result(new byte[100], label: "相机内嵌 JPEG");
        var en = Result(new byte[100], label: "Camera embedded JPEG");
        cache.Put(path, UiLanguage.Chinese, zh);
        cache.Put(path, UiLanguage.English, en);

        Assert.True(cache.TryGet(path, UiLanguage.Chinese, out var gotZh));
        Assert.True(cache.TryGet(path, UiLanguage.English, out var gotEn));
        Assert.Same(zh, gotZh);
        Assert.Same(en, gotEn);
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void MemoryCacheEvictsLeastRecentlyUsedByEntryCount()
    {
        var a = WriteTemp("a.cr2", new byte[16]);
        var b = WriteTemp("b.cr2", new byte[16]);
        var c = WriteTemp("c.cr2", new byte[16]);
        var cache = new PreviewCache(maxEntries: 2, maxBytes: 1024 * 1024);
        cache.Put(a, UiLanguage.English, Result(new byte[100], label: "A"));
        cache.Put(b, UiLanguage.English, Result(new byte[100], label: "B"));
        Assert.True(cache.TryGet(a, UiLanguage.English, out _)); // touch A → B is now oldest

        cache.Put(c, UiLanguage.English, Result(new byte[100], label: "C"));

        Assert.True(cache.TryGet(a, UiLanguage.English, out _));
        Assert.False(cache.TryGet(b, UiLanguage.English, out _));
        Assert.True(cache.TryGet(c, UiLanguage.English, out _));
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void MemoryCacheEvictsByByteBudgetAndSkipsOversizedEntries()
    {
        var a = WriteTemp("a.cr2", new byte[16]);
        var b = WriteTemp("b.cr2", new byte[16]);
        var c = WriteTemp("c.cr2", new byte[16]);
        // Each entry: 4096 metadata overhead + 5000 bytes payload = 9096 bytes; budget fits two.
        var cache = new PreviewCache(maxEntries: 10, maxBytes: 20000);
        cache.Put(a, UiLanguage.English, Result(new byte[5000]));
        cache.Put(b, UiLanguage.English, Result(new byte[5000]));
        Assert.Equal(2, cache.Count);

        cache.Put(c, UiLanguage.English, Result(new byte[5000])); // evicts A
        Assert.False(cache.TryGet(a, UiLanguage.English, out _));
        Assert.True(cache.TryGet(b, UiLanguage.English, out _));
        Assert.True(cache.TryGet(c, UiLanguage.English, out _));

        // An entry larger than the whole budget is not cached at all.
        cache.Put(a, UiLanguage.English, Result(new byte[50000]));
        Assert.False(cache.TryGet(a, UiLanguage.English, out _));
    }

    [Fact]
    public void CacheKeyInvalidatesWhenFileSizeOrWriteTimeChanges()
    {
        var path = WriteTemp("a.jpg", new byte[16]);
        var cache = new PreviewCache();
        cache.Put(path, UiLanguage.English, Result(new byte[10], label: "v1"));
        Assert.True(cache.TryGet(path, UiLanguage.English, out _));

        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(5));
        Assert.False(cache.TryGet(path, UiLanguage.English, out _));

        cache.Put(path, UiLanguage.English, Result(new byte[10], label: "v2"));
        File.WriteAllBytes(path, new byte[32]); // size changes
        Assert.False(cache.TryGet(path, UiLanguage.English, out _));
    }

    // ---- persistent disk cache ------------------------------------------------------------

    [Fact]
    public void DiskCacheRoundTripsPreviewResultAcrossInstances()
    {
        var source = WriteTemp("sample.jpg", TestFixtures.FixtureBytes("sample-exif.jpg"));
        var built = PreviewPipeline.Build(source, UiLanguage.English);
        Assert.NotNull(built.Metadata);
        Assert.NotEmpty(built.Metadata.Sections);

        string cacheDir = Path.Combine(_dir, "disk");
        var writer = new PreviewDiskCache(cacheDir, maxBytes: 10 * 1024 * 1024);
        writer.Save(source, UiLanguage.English, built);

        // A brand-new instance models a QuickLook restart.
        var reader = new PreviewDiskCache(cacheDir, maxBytes: 10 * 1024 * 1024);
        Assert.True(reader.TryLoad(source, UiLanguage.English, out var loaded));
        Assert.Equal(built.Source, loaded.Source);
        Assert.Equal(built.SourceLabel, loaded.SourceLabel);
        Assert.Equal(built.PixelWidth, loaded.PixelWidth);
        Assert.Equal(built.PixelHeight, loaded.PixelHeight);
        Assert.Equal(built.Metadata.CameraDisplay, loaded.Metadata.CameraDisplay);
        Assert.Equal(built.Metadata.LensDisplay, loaded.Metadata.LensDisplay);
        Assert.Equal(built.Metadata.Shutter, loaded.Metadata.Shutter);
        Assert.Equal(built.Metadata.Focal35, loaded.Metadata.Focal35);
        Assert.Equal(built.Metadata.AllTagCount, loaded.Metadata.AllTagCount);
        Assert.Equal(built.Metadata.Sections.Count, loaded.Metadata.Sections.Count);
        for (int i = 0; i < built.Metadata.Sections.Count; i++)
        {
            Assert.Equal(built.Metadata.Sections[i].Title, loaded.Metadata.Sections[i].Title);
            Assert.Equal(built.Metadata.Sections[i].Items.Count, loaded.Metadata.Sections[i].Items.Count);
            for (int k = 0; k < built.Metadata.Sections[i].Items.Count; k++)
            {
                Assert.Equal(built.Metadata.Sections[i].Items[k].Label, loaded.Metadata.Sections[i].Items[k].Label);
                Assert.Equal(built.Metadata.Sections[i].Items[k].Value, loaded.Metadata.Sections[i].Items[k].Value);
            }
        }
        Assert.Equal(built.Metadata.AllSections.Count, loaded.Metadata.AllSections.Count);

        // Other language / changed file are misses.
        Assert.False(reader.TryLoad(source, UiLanguage.Chinese, out _));
    }

    [Fact]
    public void DiskCacheRoundTripsResolvedPlaceFields()
    {
        var source = WriteTemp("gps.jpg", new byte[16]);
        var result = Result(new byte[10]);
        result.Metadata.HasGps = true;
        result.Metadata.Latitude = 30.2741;
        result.Metadata.Longitude = 120.1551;
        result.Metadata.Country = "China";
        result.Metadata.Region = "Zhejiang";
        result.Metadata.City = "Hangzhou";
        result.Metadata.Suburb = "Mishixiang";

        string cacheDir = Path.Combine(_dir, "disk-place");
        new PreviewDiskCache(cacheDir).Save(source, UiLanguage.Chinese, result);
        Assert.True(new PreviewDiskCache(cacheDir).TryLoad(source, UiLanguage.Chinese, out var loaded));
        Assert.True(loaded.Metadata.HasGps);
        Assert.Equal("China", loaded.Metadata.Country);
        Assert.Equal("Zhejiang", loaded.Metadata.Region);
        Assert.Equal("Hangzhou", loaded.Metadata.City);
        Assert.Equal("Mishixiang", loaded.Metadata.Suburb);
    }

    [Fact]
    public void DiskCacheRoundTripsEmbeddedJpegBytes()
    {
        var source = WriteTemp("sample.cr2", TestFixtures.BuildCr2LikeFile(out byte[] jpeg));
        var built = PreviewPipeline.Build(source, UiLanguage.English);
        Assert.Equal(PreviewSourceKind.EmbeddedJpeg, built.Source);
        Assert.NotNull(built.JpegBytes);

        string cacheDir = Path.Combine(_dir, "disk-bytes");
        new PreviewDiskCache(cacheDir).Save(source, UiLanguage.English, built);
        Assert.True(new PreviewDiskCache(cacheDir).TryLoad(source, UiLanguage.English, out var loaded));
        Assert.Equal(jpeg, loaded.JpegBytes);
        Assert.Equal(640, loaded.PixelWidth);
        Assert.Equal(480, loaded.PixelHeight);
    }

    [Fact]
    public void DiskCacheEvictsOldestEntriesOverTheBudget()
    {
        byte[] bigJpeg = new byte[12000];
        var a = WriteTemp("a.cr2", new byte[16]);
        var b = WriteTemp("b.cr2", new byte[16]);
        string cacheDir = Path.Combine(_dir, "disk-limit");
        // Each entry is roughly 4096 + 12000 bytes ≈ 16 KB; a 20 KB budget fits only one.
        var cache = new PreviewDiskCache(cacheDir, maxBytes: 20 * 1024);
        cache.Save(a, UiLanguage.English, Result(bigJpeg, label: "A"));
        File.SetLastWriteTimeUtc(Directory.GetFiles(cacheDir).Single(), DateTime.UtcNow.AddMinutes(-5));
        cache.Save(b, UiLanguage.English, Result(bigJpeg, label: "B"));

        Assert.False(cache.TryLoad(a, UiLanguage.English, out _));
        Assert.True(cache.TryLoad(b, UiLanguage.English, out var loaded));
        Assert.Equal("B", loaded.SourceLabel);
    }

    [Fact]
    public void DiskCacheTreatsCorruptEntriesAsMisses()
    {
        var source = WriteTemp("sample.jpg", TestFixtures.FixtureBytes("small.jpg"));
        string cacheDir = Path.Combine(_dir, "disk-corrupt");
        var cache = new PreviewDiskCache(cacheDir);
        cache.Save(source, UiLanguage.English, Result(new byte[256]));
        string entry = Directory.GetFiles(cacheDir).Single();
        File.WriteAllBytes(entry, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });

        Assert.False(cache.TryLoad(source, UiLanguage.English, out _));
        Assert.False(File.Exists(entry)); // corrupt entry removed
    }

    [Fact]
    public void DisabledDiskCacheDoesNothing()
    {
        var source = WriteTemp("sample.jpg", TestFixtures.FixtureBytes("small.jpg"));
        string cacheDir = Path.Combine(_dir, "disk-disabled");
        var cache = new PreviewDiskCache(cacheDir, enabled: false);
        cache.Save(source, UiLanguage.English, Result(new byte[256]));
        Assert.False(cache.TryLoad(source, UiLanguage.English, out _));
        Assert.False(Directory.Exists(cacheDir));
    }

    // ---- BuildCached: memory LRU → disk cache → real build --------------------------------

    [Fact]
    public void BuildCachedServesMemoryThenDiskThenRebuildsChangedFile()
    {
        var originalDisk = PreviewDiskCache.Shared;
        string cacheDir = Path.Combine(_dir, "disk-pipeline");
        PreviewDiskCache.Shared = new PreviewDiskCache(cacheDir, maxBytes: 10 * 1024 * 1024);
        PreviewCache.Shared.Clear();
        try
        {
            var source = WriteTemp("photo.jpg", TestFixtures.FixtureBytes("sample-exif.jpg"));

            var first = PreviewPipeline.BuildCached(source, UiLanguage.English, default, out bool hit1);
            Assert.False(hit1);
            Assert.Equal("Sony ILCE-7M5", first.Metadata.CameraDisplay);

            var second = PreviewPipeline.BuildCached(source, UiLanguage.English, default, out bool hit2);
            Assert.True(hit2);
            Assert.Same(first, second); // memory LRU hit

            PreviewCache.Shared.Clear(); // simulate QuickLook restart: only the disk cache remains
            var afterRestart = PreviewPipeline.BuildCached(source, UiLanguage.English, default, out bool hit3);
            Assert.True(hit3);
            Assert.NotSame(first, afterRestart);
            Assert.Equal(first.Metadata.CameraDisplay, afterRestart.Metadata.CameraDisplay);
            Assert.Equal(first.Metadata.LensDisplay, afterRestart.Metadata.LensDisplay);

            // Editing the file changes the key → rebuild (and refresh both caches).
            File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(5));
            var rebuilt = PreviewPipeline.BuildCached(source, UiLanguage.English, default, out bool hit4);
            Assert.False(hit4);
            Assert.NotSame(afterRestart, rebuilt);
            var rebuiltAgain = PreviewPipeline.BuildCached(source, UiLanguage.English, default, out bool hit5);
            Assert.True(hit5);
            Assert.Same(rebuilt, rebuiltAgain);
        }
        finally
        {
            PreviewDiskCache.Shared = originalDisk;
            PreviewCache.Shared.Clear();
        }
    }
}
