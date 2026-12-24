namespace WindowsBootableUsb.Core;

public sealed record UsbDevice
{
    public int PhysicalDriveNumber { get; init; }
    public string Name { get; init; } = string.Empty;
    public string InterfaceType { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public IReadOnlyList<string> Volumes { get; init; } = [];
    public string DevicePath => $@"\\.\PhysicalDrive{PhysicalDriveNumber}";
    public string SizeText => FormatSize(SizeBytes);
    public string DisplayName => $"{Name} — {DevicePath} — {SizeText}";

    public bool ContainsPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var normalizedPath = path.Replace('/', '\\');
        return Volumes.Any(volume =>
        {
            var prefix = volume.TrimEnd('\\', '/') + "\\";
            return normalizedPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static string FormatSize(long bytes)
    {
        const double gb = 1024d * 1024d * 1024d;
        return bytes >= gb ? $"{bytes / gb:0.##} GB" : $"{bytes / (1024d * 1024d):0.##} MB";
    }
}
