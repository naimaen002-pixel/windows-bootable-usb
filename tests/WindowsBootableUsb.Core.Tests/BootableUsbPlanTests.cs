using WindowsBootableUsb.Core;
using Xunit;

namespace WindowsBootableUsb.Core.Tests;

public sealed class BootableUsbPlanTests
{
    private const long Gib = 1024L * 1024L * 1024L;

    [Fact]
    public void Create_SmallWim_UsesFat32WithDataPartition()
    {
        var inspection = CreateInspection(2 * Gib, @"sources\install.wim");

        var plan = BootableUsbPlan.Create(inspection, 16 * Gib);

        Assert.Equal(BootableUsbLayout.Fat32WithDataPartition, plan.Layout);
        Assert.Equal("FAT32", plan.MainFileSystem);
        Assert.True(plan.HasDataPartition);
        Assert.False(plan.RequiresWimSplit);
    }

    [Fact]
    public void Create_LargeWim_RequiresSplit()
    {
        var inspection = CreateInspection(5 * Gib, @"sources\install.wim");

        var plan = BootableUsbPlan.Create(inspection, 16 * Gib);

        Assert.Equal(BootableUsbLayout.Fat32WithDataPartition, plan.Layout);
        Assert.True(plan.RequiresWimSplit);
        Assert.Equal(3900, plan.WimSplitFileSizeMegabytes);
    }

    [Fact]
    public void Create_LargeEsd_UsesNtfsWithFat32Efi()
    {
        var inspection = CreateInspection(5 * Gib, @"sources\install.esd");

        var plan = BootableUsbPlan.Create(inspection, 16 * Gib);

        Assert.Equal(BootableUsbLayout.NtfsWithFat32Efi, plan.Layout);
        Assert.Equal("NTFS", plan.MainFileSystem);
        Assert.False(plan.RequiresWimSplit);
        Assert.Equal(512L * 1024 * 1024, plan.EfiPartitionSizeBytes);
    }

    [Fact]
    public void Create_InsufficientCapacity_Throws()
    {
        var inspection = CreateInspection(5 * Gib, @"sources\install.wim");

        Assert.Throws<InvalidOperationException>(() => BootableUsbPlan.Create(inspection, 4 * Gib));
    }

    [Fact]
    public void Create_MissingInstallImage_Throws()
    {
        var inspection = new IsoInspection
        {
            Files = [new IsoFileEntry("bootmgr", 1)],
            HasBootManager = true,
            HasEfiBootFiles = true
        };

        Assert.Throws<InvalidDataException>(() => BootableUsbPlan.Create(inspection, 16 * Gib));
    }

    private static IsoInspection CreateInspection(long installImageSize, string installImagePath)
    {
        return new IsoInspection
        {
            Files =
            [
                new IsoFileEntry("bootmgr", 1),
                new IsoFileEntry(@"efi\boot\bootx64.efi", 1),
                new IsoFileEntry(@"boot\bcd", 1),
                new IsoFileEntry(installImagePath, installImageSize)
            ],
            InstallImageRelativePath = installImagePath,
            InstallImageSizeBytes = installImageSize,
            HasBootManager = true,
            HasEfiBootFiles = true,
            HasLegacyBootFiles = true
        };
    }
}
