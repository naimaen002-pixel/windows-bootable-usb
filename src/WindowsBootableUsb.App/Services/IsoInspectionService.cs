using System.IO;
using WindowsBootableUsb.Core;

namespace WindowsBootableUsb.App.Services;

public sealed class IsoInspectionService
{
    private const string MountScript = """
        $ErrorActionPreference = 'Stop'
        $before = @((Get-Volume | Where-Object { $_.DriveLetter } | ForEach-Object { $_.DriveLetter }))
        Mount-DiskImage -ImagePath $env:WBU_ISO_PATH -StorageType ISO -ErrorAction Stop | Out-Null
        $volume = Get-Volume | Where-Object { $_.DriveLetter -and ($before -notcontains $_.DriveLetter) } | Select-Object -First 1
        if (-not $volume) { throw 'ISO mounted but no drive letter was assigned.' }
        [Console]::Out.Write($volume.DriveLetter)
        """;

    private const string DismountScript = """
        $ErrorActionPreference = 'Stop'
        Dismount-DiskImage -ImagePath $env:WBU_ISO_PATH -StorageType ISO -ErrorAction Stop
        """;

    private readonly PowerShellService _powerShell;

    public IsoInspectionService()
    {
        _powerShell = new PowerShellService();
    }

    public async Task<MountedIso> OpenAsync(IsoImage image, CancellationToken cancellationToken = default)
    {
        if (image.SourceType == IsoSourceType.WindowsFolder)
        {
            if (!Directory.Exists(image.FilePath))
            {
                throw new DirectoryNotFoundException("پوشه ویندوز انتخاب‌شده وجود ندارد.");
            }

            return new MountedIso(image.FilePath, _ => Task.CompletedTask);
        }

        return await MountAsync(image.FilePath, cancellationToken);
    }

    public async Task<MountedIso> MountAsync(string isoPath, CancellationToken cancellationToken = default)
    {
        var output = await _powerShell.RunAsync(MountScript, isoPath, cancellationToken);
        var letter = output.Trim();
        if (letter.Length != 1 || !char.IsLetter(letter[0]))
        {
            throw new InvalidOperationException("درایو ISO mount شده قابل تشخیص نبود.");
        }

        return new MountedIso(
            $"{letter}:\\",
            cancellationToken => _powerShell.RunAsync(DismountScript, isoPath, cancellationToken));
    }

    public IsoInspection Inspect(MountedIso mountedIso)
    {
        var root = mountedIso.RootPath;
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(path => new IsoFileEntry(Path.GetRelativePath(root, path), new FileInfo(path).Length))
            .ToList();
        var installImage = files
            .Where(file => IsInstallImage(file.RelativePath))
            .OrderByDescending(file => file.SizeBytes)
            .FirstOrDefault();

        return new IsoInspection
        {
            Files = files,
            InstallImageRelativePath = installImage?.RelativePath,
            InstallImageSizeBytes = installImage?.SizeBytes ?? 0,
            HasBootManager = files.Any(file =>
                string.Equals(file.RelativePath, "bootmgr", StringComparison.OrdinalIgnoreCase)),
            HasEfiBootFiles = files.Any(file =>
                file.RelativePath.StartsWith("efi\\", StringComparison.OrdinalIgnoreCase) &&
                file.RelativePath.EndsWith(".efi", StringComparison.OrdinalIgnoreCase)),
            HasLegacyBootFiles = files.Any(file =>
                file.RelativePath.StartsWith("boot\\", StringComparison.OrdinalIgnoreCase) &&
                file.RelativePath.EndsWith("\\bcd", StringComparison.OrdinalIgnoreCase))
        };
    }

    private static bool IsInstallImage(string relativePath)
    {
        return string.Equals(relativePath, @"sources\install.wim", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(relativePath, @"sources\install.esd", StringComparison.OrdinalIgnoreCase);
    }
}
