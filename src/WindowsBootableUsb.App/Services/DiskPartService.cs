using System.Diagnostics;
using System.IO;

namespace WindowsBootableUsb.App.Services;

public sealed class DiskPartService
{
    public async Task PrepareDeviceAsync(int physicalDriveNumber, CancellationToken cancellationToken = default)
    {
        if (physicalDriveNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(physicalDriveNumber));
        }

        var scriptPath = Path.Combine(Path.GetTempPath(), $"windows-bootable-usb-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(scriptPath, $"select disk {physicalDriveNumber}\r\nclean\r\n", cancellationToken);
        try
        {
            var diskPartPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "diskpart.exe");
            var startInfo = new ProcessStartInfo
            {
                FileName = diskPartPath,
                Arguments = $"/s \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var process = Process.Start(startInfo) ??
                                throw new InvalidOperationException("diskpart could not be started.");
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }

                throw;
            }

            var output = await outputTask;
            var error = await errorTask;
            if (process.ExitCode != 0)
            {
                var details = string.IsNullOrWhiteSpace(error) ? output : error;
                throw new InvalidOperationException($"diskpart failed: {details.Trim()}");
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
}
