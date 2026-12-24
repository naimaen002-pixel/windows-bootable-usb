using System.Globalization;
using WindowsBootableUsb.Core;

namespace WindowsBootableUsb.App.Models;

public sealed record IsoImageItem
{
    public IsoImageItem(IsoImage image)
    {
        Image = image;
        SizeText = FormatSize(image.SizeBytes);
        AddedText = image.AddedAtUtc.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
    }

    public IsoImage Image { get; }
    public string Name => Image.Name;
    public string FilePath => Image.FilePath;
    public string SourceTypeText => Image.SourceType == IsoSourceType.WindowsFolder ? "پوشه ویندوز" : "فایل ISO";
    public string SizeText { get; }
    public string AddedText { get; }

    private static string FormatSize(long bytes)
    {
        const double gb = 1024d * 1024d * 1024d;
        if (bytes >= gb)
        {
            return string.Format(CultureInfo.CurrentCulture, "{0:0.##} GB", bytes / gb);
        }

        return string.Format(CultureInfo.CurrentCulture, "{0:0.##} MB", bytes / (1024d * 1024d));
    }
}
