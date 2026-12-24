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
            "SELECT DeviceID, Caption, InterfaceType, Size, SerialNumber, PNPDeviceID FROM Win32_DiskDrive WHERE InterfaceType = 'USB'");
        using var results = searcher.Get();
        foreach (ManagementObject drive in results)
        {
            using (drive)
            {
                var deviceId = drive["DeviceID"]?.ToString() ?? string.Empty;
                var match = Regex.Match(deviceId, @"PHYSICALDRIVE(\d+)", RegexOptions.IgnoreCase);
                if (!match.Success || !int.TryParse(match.Groups[1].Value, out var driveNumber))
                {
                    continue;
                }

                IReadOnlyList<string> volumes;
                try
                {
                    volumes = GetVolumes(deviceId);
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
                    InterfaceType = drive["InterfaceType"]?.ToString() ?? "USB",
                    SizeBytes = drive["Size"] is null ? 0 : Convert.ToInt64(drive["Size"]),
                    SerialNumber = drive["SerialNumber"]?.ToString() ?? string.Empty,
                    PnpDeviceId = drive["PNPDeviceID"]?.ToString() ?? string.Empty,
                    Volumes = volumes
                });
            }
        }

        return devices.OrderBy(device => device.Name).ToList();
    }

    private static IReadOnlyList<string> GetVolumes(string deviceId)
    {
        var volumes = new List<string>();
        var driveQuery = $"ASSOCIATORS OF {{Win32_DiskDrive.DeviceID='{EscapeWmiString(deviceId)}'}} " +
                         "WHERE AssocClass = Win32_DiskDriveToDiskPartition";
        using var partitionSearcher = new ManagementObjectSearcher(driveQuery);
        using var partitions = partitionSearcher.Get();
        foreach (ManagementObject partition in partitions)
        {
            using (partition)
            {
                var partitionId = partition["DeviceID"]?.ToString();
                if (string.IsNullOrWhiteSpace(partitionId))
                {
                    continue;
                }

                var diskQuery = $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{EscapeWmiString(partitionId)}'}} " +
                                "WHERE AssocClass = Win32_LogicalDiskToPartition";
                using var diskSearcher = new ManagementObjectSearcher(diskQuery);
                using var disks = diskSearcher.Get();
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

    private static string EscapeWmiString(string value)
    {
        return value.Replace("\\", "\\\\").Replace("'", "\\'");
    }
}
