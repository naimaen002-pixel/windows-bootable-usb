namespace WindowsBootableUsb.Core;

public sealed record IsoInspection
{
    public IReadOnlyList<IsoFileEntry> Files { get; init; } = [];
    public string? InstallImageRelativePath { get; init; }
    public long InstallImageSizeBytes { get; init; }
    public bool HasBootManager { get; init; }
    public bool HasEfiBootFiles { get; init; }
    public bool HasLegacyBootFiles { get; init; }
    public long TotalSizeBytes => Files.Sum(file => file.SizeBytes);
}
