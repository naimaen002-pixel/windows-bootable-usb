using System.IO.Compression;
using WindowsBootableUsb.Core;
using Xunit;

namespace WindowsBootableUsb.Core.Tests;

public sealed class ZipArchiveExtractorTests
{
    [Fact]
    public async Task ExtractAsync_ExtractsWindowsFiles()
    {
        using var temp = new TempDirectory();
        var zipPath = Path.Combine(temp.Path, "windows.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var bootManager = archive.CreateEntry("bootmgr");
            await using (var writer = new StreamWriter(bootManager.Open()))
            {
                await writer.WriteAsync("boot");
            }

            var installImage = archive.CreateEntry("sources/install.wim");
            await using (var writer = new StreamWriter(installImage.Open()))
            {
                await writer.WriteAsync("wim");
            }
        }

        var destination = Path.Combine(temp.Path, "extracted");
        var extractor = new ZipArchiveExtractor();

        await extractor.ExtractAsync(zipPath, destination);

        Assert.Equal("boot", await File.ReadAllTextAsync(Path.Combine(destination, "bootmgr")));
        Assert.Equal("wim", await File.ReadAllTextAsync(Path.Combine(destination, "sources", "install.wim")));
    }

    [Fact]
    public async Task ExtractAsync_PathTraversal_Throws()
    {
        using var temp = new TempDirectory();
        var zipPath = Path.Combine(temp.Path, "unsafe.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            archive.CreateEntry("../outside.txt");
        }

        var destination = Path.Combine(temp.Path, "extracted");
        var extractor = new ZipArchiveExtractor();

        await Assert.ThrowsAsync<InvalidOperationException>(() => extractor.ExtractAsync(zipPath, destination));
    }
}
