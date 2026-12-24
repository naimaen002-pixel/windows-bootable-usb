using System.IO;
using WindowsBootableUsb.Core;

namespace WindowsBootableUsb.App.Services;

public sealed class UsbManagerService
{
    private readonly WmiUsbDeviceService _deviceService;
    private readonly IsoInspectionService _isoService;
    private readonly DiskPartService _diskPartService;
    private readonly DismService _dismService;
    private readonly BootSectorService _bootSectorService;
    private readonly FileCopyService _fileCopyService;

    public UsbManagerService()
    {
        _deviceService = new WmiUsbDeviceService();
        _isoService = new IsoInspectionService();
        _diskPartService = new DiskPartService();
        _dismService = new DismService();
        _bootSectorService = new BootSectorService();
        _fileCopyService = new FileCopyService();
    }

    public async Task<BootableUsbPlan> PrepareAsync(
        IsoImage image,
        UsbDevice device,
        CancellationToken cancellationToken = default)
    {
        await ValidateDeviceAsync(image, device, cancellationToken);
        await using var mountedIso = await _isoService.OpenAsync(image, cancellationToken);
        var inspection = _isoService.Inspect(mountedIso);
        return BootableUsbPlan.Create(inspection, device.SizeBytes);
    }

    public async Task ExecuteAsync(
        IsoImage image,
        UsbDevice device,
        BootableUsbPlan plan,
        IProgress<UsbOperationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        await ValidateDeviceAsync(image, device, cancellationToken);
        Report(progress, UsbOperationStage.Validating, 0);
        await using var mountedIso = await _isoService.OpenAsync(image, cancellationToken);
        var inspection = _isoService.Inspect(mountedIso);
        EnsureSourceMatches(plan, inspection);

        var requiresDataLetter = plan.Layout == BootableUsbLayout.NtfsWithFat32Efi || plan.HasDataPartition;
        var letters = GetAvailableDriveLetters(requiresDataLetter ? 2 : 1);
        var bootLetter = letters[0];
        char? dataLetter = requiresDataLetter ? letters[1] : null;

        Report(progress, UsbOperationStage.Formatting, 0);
        await _diskPartService.PrepareDeviceAsync(device, plan, bootLetter, dataLetter, cancellationToken);

        var mainRoot = plan.Layout == BootableUsbLayout.Fat32WithDataPartition
            ? GetRoot(bootLetter)
            : GetRoot(dataLetter!.Value);
        var copyProgress = new Progress<double>(value =>
            Report(progress, UsbOperationStage.CopyingFiles, 10 + value * 0.7));

        if (plan.RequiresWimSplit)
        {
            var files = inspection.Files
                .Where(file => !IsInstallImage(file.RelativePath))
                .ToList();
            await _fileCopyService.CopyFilesAsync(
                files,
                mountedIso.RootPath,
                mainRoot,
                copyProgress,
                cancellationToken);
            _fileCopyService.VerifyFiles(files, mainRoot);
            Report(progress, UsbOperationStage.SplittingWim, 80);
            await _dismService.SplitWimAsync(
                Path.Combine(mountedIso.RootPath, plan.InstallImageRelativePath!),
                Path.Combine(mainRoot, "sources"),
                plan.WimSplitFileSizeMegabytes,
                cancellationToken);
            Report(progress, UsbOperationStage.SplittingWim, 90);
        }
        else
        {
            await _fileCopyService.CopyFilesAsync(
                inspection.Files,
                mountedIso.RootPath,
                mainRoot,
                copyProgress,
                cancellationToken);
            _fileCopyService.VerifyFiles(inspection.Files, mainRoot);
        }

        EnsureEfiFallback(mainRoot);

        if (plan.Layout == BootableUsbLayout.NtfsWithFat32Efi)
        {
            var bootFiles = inspection.Files.Where(file => IsBootFile(file.RelativePath)).ToList();
            var bootProgress = new Progress<double>(value =>
                Report(progress, UsbOperationStage.ConfiguringBoot, 90 + value * 0.05));
            await _fileCopyService.CopyFilesAsync(
                bootFiles,
                mountedIso.RootPath,
                GetRoot(bootLetter),
                bootProgress,
                cancellationToken);
            _fileCopyService.VerifyFiles(bootFiles, GetRoot(bootLetter));
            EnsureEfiFallback(GetRoot(bootLetter));
        }

        Report(progress, UsbOperationStage.ConfiguringBoot, 95);
        await _bootSectorService.ConfigureAsync(bootLetter, cancellationToken);
        Report(progress, UsbOperationStage.Completed, 100);
    }

    private async Task ValidateDeviceAsync(
        IsoImage image,
        UsbDevice device,
        CancellationToken cancellationToken)
    {
        var sourceExists = image.SourceType == IsoSourceType.WindowsFolder
            ? Directory.Exists(image.FilePath)
            : File.Exists(image.FilePath);
        if (!sourceExists)
        {
            throw new FileNotFoundException("منبع انتخاب‌شده روی دیسک وجود ندارد.", image.FilePath);
        }

        if (device.ContainsPath(image.FilePath))
        {
            throw new InvalidOperationException("فایل ISO روی همان فلشی قرار دارد که می‌خواهید بازنویسی شود.");
        }

        var currentDevice = (await _deviceService.GetUsbDevicesAsync(cancellationToken))
            .FirstOrDefault(item => item.PhysicalDriveNumber == device.PhysicalDriveNumber);
        if (currentDevice is null)
        {
            throw new InvalidOperationException("فلش انتخاب‌شده از کامپیوتر جدا شده است.");
        }

        if (!device.Matches(currentDevice))
        {
            throw new InvalidOperationException("دیسک انتخاب‌شده تغییر کرده است؛ لطفاً فلش را دوباره انتخاب کنید.");
        }
    }

    private static void EnsureSourceMatches(BootableUsbPlan plan, IsoInspection inspection)
    {
        if (inspection.TotalSizeBytes != plan.TotalSizeBytes ||
            !string.Equals(
                inspection.InstallImageRelativePath,
                plan.InstallImageRelativePath,
                StringComparison.OrdinalIgnoreCase) ||
            inspection.InstallImageSizeBytes != plan.InstallImageSizeBytes)
        {
            throw new InvalidOperationException("محتوای ISO نسبت به مرحله بررسی تغییر کرده است.");
        }
    }

    private static List<char> GetAvailableDriveLetters(int count)
    {
        var usedLetters = DriveInfo.GetDrives()
            .Select(drive => char.ToUpperInvariant(drive.Name[0]))
            .ToHashSet();
        var letters = new List<char>();
        for (var letter = 'C'; letter <= 'Z' && letters.Count < count; letter++)
        {
            if (!usedLetters.Contains(letter))
            {
                letters.Add(letter);
            }
        }

        if (letters.Count < count)
        {
            throw new InvalidOperationException("حرف درایو آزاد برای عملیات پیدا نشد.");
        }

        return letters;
    }

    private static bool IsBootFile(string relativePath)
    {
        return string.Equals(relativePath, "bootmgr", StringComparison.OrdinalIgnoreCase) ||
               relativePath.StartsWith("boot\\", StringComparison.OrdinalIgnoreCase) ||
               relativePath.StartsWith("efi\\", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsInstallImage(string relativePath)
    {
        return string.Equals(relativePath, @"sources\install.wim", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(relativePath, @"sources\install.esd", StringComparison.OrdinalIgnoreCase);
    }

    private static void EnsureEfiFallback(string root)
    {
        var fallbackPath = Path.Combine(root, "efi", "boot", "bootx64.efi");
        if (File.Exists(fallbackPath))
        {
            return;
        }

        var sourcePath = Path.Combine(root, "efi", "Microsoft", "Boot", "bootmgfw.efi");
        if (!File.Exists(sourcePath))
        {
            return;
        }

        var directory = Path.GetDirectoryName(fallbackPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.Copy(sourcePath, fallbackPath, true);
    }

    private static string GetRoot(char letter)
    {
        return $"{letter}:\\";
    }

    private static void Report(
        IProgress<UsbOperationProgress>? progress,
        UsbOperationStage stage,
        double percentage)
    {
        progress?.Report(new UsbOperationProgress(stage, percentage));
    }
}
