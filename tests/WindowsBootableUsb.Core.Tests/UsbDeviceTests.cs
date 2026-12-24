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

    [Fact]
    public void Matches_ChecksDiskIdentityAndCapacity()
    {
        var device = new UsbDevice
        {
            PhysicalDriveNumber = 2,
            SizeBytes = 16_000_000_000,
            SerialNumber = "USB123",
            Name = "Flash"
        };
        var sameDevice = device with { };
        var differentCapacity = device with { SizeBytes = 32_000_000_000 };
        var differentSerial = device with { SerialNumber = "USB456" };

        Assert.True(device.Matches(sameDevice));
        Assert.False(device.Matches(differentCapacity));
        Assert.False(device.Matches(differentSerial));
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
