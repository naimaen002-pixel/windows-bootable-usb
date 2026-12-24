using WindowsBootableUsb.Core;
using Xunit;

namespace WindowsBootableUsb.Core.Tests;

public sealed class FileCopyServiceTests
{
    [Fact]
    public async Task CopyFilesAsync_CopiesFilesAndReportsProgress()
    {
        using var temp = new TempDirectory();
        var sourceRoot = Path.Combine(temp.Path, "source");
        var targetRoot = Path.Combine(temp.Path, "target");
        Directory.CreateDirectory(sourceRoot);
        Directory.CreateDirectory(targetRoot);
        var nestedRelativePath = Path.Combine("folder", "b.txt");
        await File.WriteAllTextAsync(Path.Combine(sourceRoot, "a.txt"), "abc");
        var nestedSource = Path.Combine(sourceRoot, nestedRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(nestedSource)!);
        await File.WriteAllTextAsync(nestedSource, "def");
        var files = new List<IsoFileEntry>
        {
            new("a.txt", 3),
            new(nestedRelativePath, 3)
        };
        var progress = new List<double>();
        var service = new FileCopyService();

        await service.CopyFilesAsync(files, sourceRoot, targetRoot, new InlineProgress<double>(progress.Add));

        Assert.Equal("abc", await File.ReadAllTextAsync(Path.Combine(targetRoot, "a.txt")));
        Assert.Equal("def", await File.ReadAllTextAsync(Path.Combine(targetRoot, nestedRelativePath)));
        Assert.Equal(100, progress[^1]);
        service.VerifyFiles(files, targetRoot);
    }

    [Fact]
    public async Task CopyFilesAsync_PathTraversal_Throws()
    {
        using var temp = new TempDirectory();
        var sourceRoot = Path.Combine(temp.Path, "source");
        var targetRoot = Path.Combine(temp.Path, "target");
        Directory.CreateDirectory(sourceRoot);
        Directory.CreateDirectory(targetRoot);
        var files = new List<IsoFileEntry> { new(Path.Combine("..", "outside.txt"), 1) };
        var service = new FileCopyService();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CopyFilesAsync(files, sourceRoot, targetRoot));
    }

    [Fact]
    public void VerifyFiles_MismatchedSize_Throws()
    {
        using var temp = new TempDirectory();
        var targetRoot = Path.Combine(temp.Path, "target");
        Directory.CreateDirectory(targetRoot);
        var targetPath = Path.Combine(targetRoot, "windows.wim");
        File.WriteAllText(targetPath, "short");
        var service = new FileCopyService();
        var files = new List<IsoFileEntry> { new("windows.wim", 100) };

        Assert.Throws<InvalidOperationException>(() => service.VerifyFiles(files, targetRoot));
    }

    private sealed class InlineProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;

        public InlineProgress(Action<T> handler)
        {
            _handler = handler;
        }

        public void Report(T value)
        {
            _handler(value);
        }
    }
}
