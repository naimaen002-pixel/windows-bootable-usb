namespace WindowsBootableUsb.Core;

public sealed record IsoImage
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string FilePath { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public DateTimeOffset AddedAtUtc { get; init; }
    public IsoSourceType SourceType { get; init; } = IsoSourceType.IsoFile;
}
