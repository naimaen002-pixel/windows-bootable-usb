using System.IO;

namespace WindowsBootableUsb.App.Services;

public sealed class BootSectorService
{
    private readonly ProcessRunner _runner = new();

    public Task ConfigureAsync(char bootLetter, CancellationToken cancellationToken = default)
    {
        var bootSectorPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "bootsect.exe");
        return _runner.RunAsync(
            bootSectorPath,
            ["/NT60", $"{bootLetter}:", "/force"],
            cancellationToken: cancellationToken);
    }
}
