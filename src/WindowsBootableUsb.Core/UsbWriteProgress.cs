namespace WindowsBootableUsb.Core;

public sealed record UsbWriteProgress(long BytesWritten, long TotalBytes)
{
    public double Percentage => TotalBytes <= 0 ? 0 : Math.Min(100, BytesWritten * 100d / TotalBytes);
}
