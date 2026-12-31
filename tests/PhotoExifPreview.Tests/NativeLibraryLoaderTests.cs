using PhotoExifPreview.Core;
using Xunit;

namespace PhotoExifPreview.Tests;

public class NativeLibraryLoaderTests
{
    [Fact]
    public void ArchitectureFolderMatchesProcessArchitecture()
    {
        string folder = NativeLibraryLoader.ArchitectureFolder;
        Assert.Contains(folder, new[] { "x64", "x86", "arm64", "other" });
        if (NativeLibraryLoader.ProcessArchitecture == NativeArchitecture.Arm64)
            Assert.Equal("arm64", folder);
    }

    [Fact]
    public void ResolveDllPathPrefersArchitectureSubfolder()
    {
        string root = Path.Combine(Path.GetTempPath(), "gpsq-native-" + Guid.NewGuid().ToString("N"));
        try
        {
            string archDir = Path.Combine(root, NativeLibraryLoader.ArchitectureFolder);
            Directory.CreateDirectory(archDir);
            string archDll = Path.Combine(archDir, "lib.dll");
            File.WriteAllBytes(archDll, new byte[] { 0 });
            File.WriteAllBytes(Path.Combine(root, "lib.dll"), new byte[] { 0 });

            string resolved = NativeLibraryLoader.ResolveDllPath(root, "lib.dll");
            Assert.Equal(archDll, resolved);
            Assert.Null(NativeLibraryLoader.ResolveDllPath(root, "missing.dll"));
            Assert.Null(NativeLibraryLoader.ResolveDllPath(null, "lib.dll"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void FlatDllsAreOnlyUsedOnX64()
    {
        string root = Path.Combine(Path.GetTempPath(), "gpsq-native-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllBytes(Path.Combine(root, "lib.dll"), new byte[] { 0 });
            string resolved = NativeLibraryLoader.ResolveDllPath(root, "lib.dll");
            if (NativeLibraryLoader.ProcessArchitecture == NativeArchitecture.X64)
                Assert.Equal(Path.Combine(root, "lib.dll"), resolved);
            else
                Assert.Null(resolved); // x86 / arm64 need their own architecture subfolder
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
