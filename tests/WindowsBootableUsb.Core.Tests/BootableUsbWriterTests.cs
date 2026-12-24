using WindowsBootableUsb.Core;
using Xunit;

namespace WindowsBootableUsb.Core.Tests;

public sealed class BootableUsbWriterTests
{
    [Fact]
    public async Task WriteAsync_CopiesIsoAndReportsProgress()
    {
        using var temp = new TempDirectory();
        var sourcePath = Path.Combine(temp.Path, "windows.iso");
        var targetPath = Path.Combine(temp.Path, "target.img");
        var source = new byte[2 * 1024 * 1024 + 123];
        new Random(42).NextBytes(source);
        await File.WriteAllBytesAsync(sourcePath, source);
        await File.WriteAllBytesAsync(targetPath, new byte[4 * 1024 * 1024]);
        var progress = new List<UsbWriteProgress>();
        var writer = new BootableUsbWriter();

        await writer.WriteAsync(sourcePath, targetPath, new InlineProgress<UsbWriteProgress>(progress.Add));

        var target = await File.ReadAllBytesAsync(targetPath);
        Assert.Equal(source, target[..source.Length]);
        Assert.Equal(source.Length, progress[^1].BytesWritten);
        Assert.Equal(100, progress[^1].Percentage);
    }

    [Fact]
    public async Task WriteAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        using var temp = new TempDirectory();
        var sourcePath = Path.Combine(temp.Path, "windows.iso");
        var targetPath = Path.Combine(temp.Path, "target.img");
        await File.WriteAllBytesAsync(sourcePath, [1, 2, 3]);
        await File.WriteAllBytesAsync(targetPath, new byte[10]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var writer = new BootableUsbWriter();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            writer.WriteAsync(sourcePath, targetPath, cancellationToken: cancellation.Token));
    }

    [Fact]
    public async Task WriteAsync_EmptyIso_ThrowsInvalidDataException()
    {
        using var temp = new TempDirectory();
        var sourcePath = Path.Combine(temp.Path, "empty.iso");
        var targetPath = Path.Combine(temp.Path, "target.img");
        await File.WriteAllBytesAsync(sourcePath, Array.Empty<byte>());
        await File.WriteAllBytesAsync(targetPath, new byte[10]);
        var writer = new BootableUsbWriter();

        await Assert.ThrowsAsync<InvalidDataException>(() => writer.WriteAsync(sourcePath, targetPath));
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
