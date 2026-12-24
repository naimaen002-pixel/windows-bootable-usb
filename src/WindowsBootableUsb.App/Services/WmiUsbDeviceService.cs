using System.IO;
using System.Management;
using System.Text.RegularExpressions;
using WindowsBootableUsb.Core;

namespace WindowsBootableUsb.App.Services;

public sealed class WmiUsbDeviceService
{
    public Task<IReadOnlyList<UsbDevice>> GetUsbDevicesAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(GetUsbDevices, cancellationToken);
    }

    private static IReadOnlyList<UsbDevice> GetUsbDevices()
    {
        var devices = new List<UsbDevice>();
        var systemDrive = GetSystemDrive();
        using var searcher = new ManagementObjectSearcher(
            "SELECT DeviceID, Caption, InterfaceType, Size, SerialNumber, PNPDeviceID FROM Win32_DiskDrive");
        using var results = searcher.Get();
        foreach (ManagementObject drive in results)
        {
            using (drive)
            {
                var interfaceType = drive["InterfaceType"]?.ToString() ?? string.Empty;
                var pnpDeviceId = drive["PNPDeviceID"]?.ToString() ?? string.Empty;
                var isUsb = string.Equals(interfaceType, "USB", StringComparison.OrdinalIgnoreCase) ||
                            pnpDeviceId.Contains("USB", StringComparison.OrdinalIgnoreCase);
                if (!isUsb)
                {
                    continue;
                }

                var deviceId = drive["DeviceID"]?.ToString() ?? string.Empty;
                var match = Regex.Match(deviceId, @"PHYSICALDRIVE(\d+)", RegexOptions.IgnoreCase);
                if (!match.Success || !int.TryParse(match.Groups[1].Value, out var driveNumber))
                {
                    continue;
                }

                IReadOnlyList<string> volumes;
                try
                {
                    volumes = GetVolumes(drive);
                }
                catch (ManagementException)
                {
                    continue;
                }

                if (systemDrive is not null && volumes.Contains(systemDrive, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                devices.Add(new UsbDevice
                {
                    PhysicalDriveNumber = driveNumber,
                    Name = drive["Caption"]?.ToString() ?? $"USB Drive {driveNumber}",
                    InterfaceType = interfaceType,
                    SizeBytes = drive["Size"] is null ? 0 : Convert.ToInt64(drive["Size"]),
                    SerialNumber = drive["SerialNumber"]?.ToString() ?? string.Empty,
                    PnpDeviceId = pnpDeviceId,
                    Volumes = volumes
                });
            }
        }

        return devices.OrderBy(device => device.Name).ToList();
    }

    private static IReadOnlyList<string> GetVolumes(ManagementObject drive)
    {
        var volumes = new List<string>();
        using var partitions = drive.GetRelated("Win32_DiskPartition");
        foreach (ManagementObject partition in partitions)
        {
            using (partition)
            {
                using var disks = partition.GetRelated("Win32_LogicalDisk");
                foreach (ManagementObject disk in disks)
                {
                    using (disk)
                    {
                        var name = disk["Name"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            volumes.Add(name);
                        }
                    }
                }
            }
        }

        return volumes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string? GetSystemDrive()
    {
        var systemPath = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var root = Path.GetPathRoot(systemPath);
        return root?.TrimEnd('\\', '/');
    }
}
