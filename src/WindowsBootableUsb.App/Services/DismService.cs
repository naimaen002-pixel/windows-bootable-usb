using System.IO;

namespace WindowsBootableUsb.App.Services;

public sealed class DismService
{
    private readonly ProcessRunner _runner = new();

    public async Task SplitWimAsync(
        string sourceWimPath,
        string destinationFolder,
        int fileSizeMegabytes,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(destinationFolder);
        var swmPath = Path.Combine(destinationFolder, "install.swm");
        var dismPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "Dism.exe");
        var arguments = new List<string>
        {
            "/Split-Image",
            $"/ImageFile:{sourceWimPath}",
            $"/SWMFile:{swmPath}",
            $"/FileSize:{fileSizeMegabytes}"
        };
        await _runner.RunAsync(dismPath, arguments, cancellationToken: cancellationToken);
        if (!File.Exists(swmPath) ||
            !Directory.EnumerateFiles(destinationFolder, "install*.swm", SearchOption.TopDirectoryOnly).Any())
        {
            throw new InvalidOperationException("تقسیم install.wim با موفقیت انجام نشد.");
        }
    }
}
