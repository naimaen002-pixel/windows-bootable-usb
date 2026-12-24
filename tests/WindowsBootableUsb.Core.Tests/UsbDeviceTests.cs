using WindowsBootableUsb.Core;
using Xunit;

namespace WindowsBootableUsb.Core.Tests;

public sealed class UsbDeviceTests
{
    [Fact]
    public void DevicePath_UsesPhysicalDriveNumber()
    {
        var device = new UsbDevice { PhysicalDriveNumber = 3 };

        Assert.Equal(@"\\.\PhysicalDrive3", device.DevicePath);
    }

    [Theory]
    [InlineData(@"E:\isos\windows.iso", true)]
    [InlineData(@"e:/isos/windows.iso", true)]
    [InlineData(@"C:\isos\windows.iso", false)]
    public void ContainsPath_ChecksOnlyDeviceVolumes(string path, bool expected)
    {
        var device = new UsbDevice { Volumes = ["E:"] };

        Assert.Equal(expected, device.ContainsPath(path));
    }
}
