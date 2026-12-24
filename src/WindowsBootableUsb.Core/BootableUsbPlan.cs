namespace WindowsBootableUsb.Core;

public sealed record BootableUsbPlan
{
    private const long Gib = 1024L * 1024L * 1024L;
    private const long Mib = 1024L * 1024L;
    private const long Fat32MaxFileSize = 4_294_967_295L;
    private const long MaxFat32PartitionSize = 30L * Gib;

    public BootableUsbLayout Layout { get; init; }
    public long MainPartitionSizeBytes { get; init; }
    public long EfiPartitionSizeBytes { get; init; }
    public bool HasDataPartition { get; init; }
    public bool RequiresWimSplit { get; init; }
    public int WimSplitFileSizeMegabytes { get; init; }
    public long TotalSizeBytes { get; init; }
    public string? InstallImageRelativePath { get; init; }
    public long InstallImageSizeBytes { get; init; }
    public bool SupportsLegacyBoot { get; init; }
    public string MainFileSystem => Layout == BootableUsbLayout.Fat32WithDataPartition ? "FAT32" : "NTFS";

    public static BootableUsbPlan Create(IsoInspection inspection, long deviceSizeBytes)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        if (deviceSizeBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deviceSizeBytes));
        }

        if (string.IsNullOrWhiteSpace(inspection.InstallImageRelativePath))
        {
            throw new InvalidDataException("install.wim یا install.esd در ISO پیدا نشد.");
        }

        if (!inspection.HasBootManager || !inspection.HasEfiBootFiles)
        {
            throw new InvalidDataException("فایل‌های بوت ویندوز در ISO پیدا نشدند.");
        }

        var totalSize = inspection.TotalSizeBytes;
        var requiredSize = totalSize + Gib;
        if (requiredSize > deviceSizeBytes)
        {
            throw new InvalidOperationException("ظرفیت فلش برای فایل‌های این ISO کافی نیست.");
        }

        var isWim = inspection.InstallImageRelativePath.EndsWith(".wim", StringComparison.OrdinalIgnoreCase);
        var installTooLargeForFat32 = inspection.InstallImageSizeBytes > Fat32MaxFileSize;
        var useNtfsEfi = (installTooLargeForFat32 && !isWim) || requiredSize > MaxFat32PartitionSize;

        if (useNtfsEfi)
        {
            var efiSize = 512L * Mib;
            if (efiSize + requiredSize > deviceSizeBytes)
            {
                throw new InvalidOperationException("ظرفیت فلش برای پارتیشن بوت و فایل‌های ویندوز کافی نیست.");
            }

            return new BootableUsbPlan
            {
                Layout = BootableUsbLayout.NtfsWithFat32Efi,
                MainPartitionSizeBytes = deviceSizeBytes - efiSize,
                EfiPartitionSizeBytes = efiSize,
                HasDataPartition = false,
                RequiresWimSplit = false,
                TotalSizeBytes = totalSize,
                InstallImageRelativePath = inspection.InstallImageRelativePath,
                InstallImageSizeBytes = inspection.InstallImageSizeBytes,
                SupportsLegacyBoot = inspection.HasLegacyBootFiles
            };
        }

        var mainSize = Math.Min(Math.Max(4L * Gib, requiredSize), deviceSizeBytes);
        mainSize = Math.Min(mainSize, MaxFat32PartitionSize);
        var hasDataPartition = deviceSizeBytes - mainSize >= Gib;
        if (!hasDataPartition && deviceSizeBytes <= MaxFat32PartitionSize)
        {
            mainSize = deviceSizeBytes;
        }

        return new BootableUsbPlan
        {
            Layout = BootableUsbLayout.Fat32WithDataPartition,
            MainPartitionSizeBytes = mainSize,
            EfiPartitionSizeBytes = 0,
            HasDataPartition = hasDataPartition,
            RequiresWimSplit = isWim && installTooLargeForFat32,
            WimSplitFileSizeMegabytes = isWim && installTooLargeForFat32 ? 3900 : 0,
            TotalSizeBytes = totalSize,
            InstallImageRelativePath = inspection.InstallImageRelativePath,
            InstallImageSizeBytes = inspection.InstallImageSizeBytes,
            SupportsLegacyBoot = inspection.HasLegacyBootFiles
        };
    }
}
