using System.IO;
using WindowsBootableUsb.Core;

namespace WindowsBootableUsb.App.Services;

public sealed class DiskPartService
{
    private const long Mib = 1024L * 1024L;
    private readonly ProcessRunner _runner = new();

    public async Task PrepareDeviceAsync(
        UsbDevice device,
        BootableUsbPlan plan,
        char bootLetter,
        char? dataLetter,
        CancellationToken cancellationToken = default)
    {
        var script = BuildScript(device, plan, bootLetter, dataLetter);
        var scriptPath = Path.Combine(Path.GetTempPath(), $"windows-usb-manager-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(scriptPath, script, cancellationToken);
        try
        {
            var diskPartPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "diskpart.exe");
            await _runner.RunAsync(diskPartPath, ["/s", scriptPath], cancellationToken: cancellationToken);
            VerifyVolume(bootLetter, plan.Layout == BootableUsbLayout.Fat32WithDataPartition ? "FAT32" : "FAT32");
            if (plan.Layout == BootableUsbLayout.NtfsWithFat32Efi && dataLetter is not null)
            {
                VerifyVolume(dataLetter.Value, "NTFS");
            }
            else if (plan.HasDataPartition && dataLetter is not null)
            {
                VerifyVolume(dataLetter.Value, "NTFS");
            }
        }
        finally
        {
            if (File.Exists(scriptPath))
            {
                File.Delete(scriptPath);
            }
        }
    }

    public static string BuildScript(
        UsbDevice device,
        BootableUsbPlan plan,
        char bootLetter,
        char? dataLetter)
    {
        var lines = new List<string>
        {
            $"select disk {device.PhysicalDriveNumber}",
            "clean",
            "convert mbr"
        };

        if (plan.Layout == BootableUsbLayout.Fat32WithDataPartition)
        {
            if (plan.HasDataPartition)
            {
                if (dataLetter is null)
                {
                    throw new ArgumentException("A data drive letter is required.", nameof(dataLetter));
                }

                lines.Add($"create partition primary size={plan.MainPartitionSizeBytes / Mib}");
                lines.Add("format quick fs=fat32 label=\"WINUSB\"");
                lines.Add($"assign letter={bootLetter}");
                lines.Add("create partition primary");
                lines.Add("format quick fs=ntfs label=\"DATA\"");
                lines.Add($"assign letter={dataLetter}");
                lines.Add("select partition 1");
                lines.Add("active");
            }
            else
            {
                lines.Add("create partition primary");
                lines.Add("format quick fs=fat32 label=\"WINUSB\"");
                lines.Add($"assign letter={bootLetter}");
                lines.Add("active");
            }
        }
        else
        {
            if (dataLetter is null)
            {
                throw new ArgumentException("A data drive letter is required.", nameof(dataLetter));
            }

            lines.Add($"create partition primary size={plan.EfiPartitionSizeBytes / Mib}");
            lines.Add("format quick fs=fat32 label=\"EFI\"");
            lines.Add($"assign letter={bootLetter}");
            lines.Add("create partition primary");
            lines.Add("format quick fs=ntfs label=\"WINUSB\"");
            lines.Add($"assign letter={dataLetter}");
            lines.Add("select partition 1");
            lines.Add("active");
        }

        return string.Join("\r\n", lines) + "\r\n";
    }

    private static void VerifyVolume(char letter, string expectedFileSystem)
    {
        var drive = DriveInfo.GetDrives().FirstOrDefault(item =>
            string.Equals(item.Name, $"{letter}:\\", StringComparison.OrdinalIgnoreCase));
        if (drive is null || !drive.IsReady ||
            !string.Equals(drive.DriveFormat, expectedFileSystem, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"پارتیشن {letter}: پس از فرمت قابل تأیید نبود.");
        }
    }
}
