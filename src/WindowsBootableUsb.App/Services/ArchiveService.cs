using System.IO;
using WindowsBootableUsb.Core;

namespace WindowsBootableUsb.App.Services;

public sealed class ArchiveService
{
    private readonly ProcessRunner _runner = new();
    private readonly ZipArchiveExtractor _zipExtractor = new();

    public Task ExtractAsync(
        string archivePath,
        string destinationFolder,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(archivePath);
        if (string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase))
        {
            return _zipExtractor.ExtractAsync(archivePath, destinationFolder, cancellationToken);
        }

        if (string.Equals(extension, ".rar", StringComparison.OrdinalIgnoreCase))
        {
            return ExtractRarAsync(archivePath, destinationFolder, cancellationToken);
        }

        throw new NotSupportedException("فقط فایل‌های ZIP و RAR پشتیبانی می‌شوند.");
    }

    private async Task ExtractRarAsync(
        string archivePath,
        string destinationFolder,
        CancellationToken cancellationToken)
    {
        var toolPath = FindRarTool();
        if (toolPath is null)
        {
            throw new InvalidOperationException("برای بازکردن RAR، WinRAR یا unrar را روی ویندوز نصب کنید.");
        }

        Directory.CreateDirectory(destinationFolder);
        var arguments = new List<string>
        {
            "x",
            "-o+",
            "-p-",
            archivePath,
            destinationFolder + Path.DirectorySeparatorChar
        };
        await _runner.RunAsync(toolPath, arguments, cancellationToken: cancellationToken);
    }

    private static string? FindRarTool()
    {
        var systemPath = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var candidates = new[]
        {
            Path.Combine(programFiles, "WinRAR", "WinRAR.exe"),
            Path.Combine(programFilesX86, "WinRAR", "WinRAR.exe"),
            Path.Combine(systemPath, "unrar.exe"),
            Path.Combine(systemPath, "WinRAR", "WinRAR.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }
}
