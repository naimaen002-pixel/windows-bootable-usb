namespace WindowsBootableUsb.Core;

public sealed class BootableUsbWriter
{
    private const int BufferSize = 1024 * 1024;

    public Task WriteAsync(
        IsoImage image,
        UsbDevice device,
        IProgress<UsbWriteProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(device);
        if (device.PhysicalDriveNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(device), "A valid physical drive number is required.");
        }

        return WriteAsync(image.FilePath, device.DevicePath, progress, cancellationToken);
    }

    public async Task WriteAsync(
        string isoFilePath,
        string targetPath,
        IProgress<UsbWriteProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(isoFilePath))
        {
            throw new ArgumentException("An ISO file path is required.", nameof(isoFilePath));
        }

        if (string.IsNullOrWhiteSpace(targetPath))
        {
            throw new ArgumentException("A target device path is required.", nameof(targetPath));
        }

        var fullIsoPath = Path.GetFullPath(isoFilePath);
        if (string.Equals(fullIsoPath, Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The ISO file cannot also be the target device.", nameof(targetPath));
        }

        await using var source = new FileStream(
            fullIsoPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (source.Length == 0)
        {
            throw new InvalidDataException("The selected ISO file is empty.");
        }

        await using var target = new FileStream(
            targetPath,
            FileMode.Open,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            FileOptions.Asynchronous);
        target.Position = 0;

        var buffer = new byte[BufferSize];
        long totalWritten = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            totalWritten += read;
            progress?.Report(new UsbWriteProgress(totalWritten, source.Length));
        }

        await target.FlushAsync(cancellationToken);
        progress?.Report(new UsbWriteProgress(totalWritten, source.Length));
    }
}
