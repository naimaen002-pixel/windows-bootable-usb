using WindowsBootableUsb.Core;
using Xunit;

namespace WindowsBootableUsb.Core.Tests;

public sealed class IsoLibraryTests
{
    [Fact]
    public async Task AddAsync_PersistsImage()
    {
        using var temp = new TempDirectory();
        var isoPath = Path.Combine(temp.Path, "windows.iso");
        await File.WriteAllBytesAsync(isoPath, new byte[1024]);
        var library = new IsoLibrary(Path.Combine(temp.Path, "library.json"));

        var added = await library.AddAsync(isoPath);
        var loaded = await library.LoadAsync();

        var image = Assert.Single(loaded);
        Assert.Equal(added.Id, image.Id);
        Assert.Equal("windows", image.Name);
        Assert.Equal(1024, image.SizeBytes);
        Assert.Equal(Path.GetFullPath(isoPath), image.FilePath);
    }

    [Fact]
    public async Task AddAsync_SamePath_DoesNotDuplicateImage()
    {
        using var temp = new TempDirectory();
        var isoPath = Path.Combine(temp.Path, "windows.iso");
        await File.WriteAllBytesAsync(isoPath, [1, 2, 3]);
        var library = new IsoLibrary(Path.Combine(temp.Path, "library.json"));

        var first = await library.AddAsync(isoPath);
        var second = await library.AddAsync(isoPath);

        Assert.Equal(first.Id, second.Id);
        Assert.Single(await library.LoadAsync());
    }

    [Fact]
    public async Task RemoveAsync_RemovesImageFromLibrary()
    {
        using var temp = new TempDirectory();
        var isoPath = Path.Combine(temp.Path, "windows.iso");
        await File.WriteAllBytesAsync(isoPath, [1, 2, 3]);
        var library = new IsoLibrary(Path.Combine(temp.Path, "library.json"));
        var image = await library.AddAsync(isoPath);

        Assert.True(await library.RemoveAsync(image.Id));
        Assert.False(await library.RemoveAsync(image.Id));
        Assert.Empty(await library.LoadAsync());
    }

    [Fact]
    public async Task AddAsync_WindowsFolder_PersistsFolderSource()
    {
        using var temp = new TempDirectory();
        var windowsFolder = Path.Combine(temp.Path, "Windows11");
        Directory.CreateDirectory(Path.Combine(windowsFolder, "sources"));
        await File.WriteAllTextAsync(Path.Combine(windowsFolder, "bootmgr"), "boot");
        await File.WriteAllTextAsync(Path.Combine(windowsFolder, "sources", "install.wim"), "wim");
        var library = new IsoLibrary(Path.Combine(temp.Path, "library.json"));

        var added = await library.AddAsync(windowsFolder);
        var loaded = Assert.Single(await library.LoadAsync());

        Assert.Equal(IsoSourceType.WindowsFolder, added.SourceType);
        Assert.Equal("Windows11", added.Name);
        Assert.True(added.SizeBytes > 0);
        Assert.Equal(IsoSourceType.WindowsFolder, loaded.SourceType);
    }

    [Fact]
    public async Task LoadAsync_MissingLibrary_ReturnsEmptyList()
    {
        using var temp = new TempDirectory();
        var library = new IsoLibrary(Path.Combine(temp.Path, "missing.json"));

        Assert.Empty(await library.LoadAsync());
    }

    [Fact]
    public async Task AddAsync_NonIsoFile_ThrowsArgumentException()
    {
        using var temp = new TempDirectory();
        var filePath = Path.Combine(temp.Path, "windows.txt");
        await File.WriteAllTextAsync(filePath, "not an iso");
        var library = new IsoLibrary(Path.Combine(temp.Path, "library.json"));

        await Assert.ThrowsAsync<ArgumentException>(() => library.AddAsync(filePath));
    }
}
