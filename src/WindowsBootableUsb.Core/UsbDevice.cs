namespace WindowsBootableUsb.Core;

public sealed record UsbDevice
{
    public int PhysicalDriveNumber { get; init; }
    public string Name { get; init; } = string.Empty;
    public string InterfaceType { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string SerialNumber { get; init; } = string.Empty;
    public string PnpDeviceId { get; init; } = string.Empty;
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

    public bool Matches(UsbDevice other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (PhysicalDriveNumber != other.PhysicalDriveNumber || SizeBytes != other.SizeBytes)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(SerialNumber) && !string.IsNullOrWhiteSpace(other.SerialNumber))
        {
            return string.Equals(SerialNumber, other.SerialNumber, StringComparison.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrWhiteSpace(PnpDeviceId) && !string.IsNullOrWhiteSpace(other.PnpDeviceId))
        {
            return string.Equals(PnpDeviceId, other.PnpDeviceId, StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatSize(long bytes)
    {
        const double gb = 1024d * 1024d * 1024d;
        return bytes >= gb ? $"{bytes / gb:0.##} GB" : $"{bytes / (1024d * 1024d):0.##} MB";
    }
}
