using System.IO;
using System.Text;

namespace WindowsBootableUsb.App.Services;

public sealed class PowerShellService
{
    private readonly ProcessRunner _runner = new();

    public Task<string> RunAsync(
        string script,
        string? isoPath = null,
        CancellationToken cancellationToken = default)
    {
        var encodedCommand = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var arguments = new List<string>
        {
            "-NoProfile",
            "-NonInteractive",
            "-ExecutionPolicy",
            "Bypass",
            "-EncodedCommand",
            encodedCommand
        };
        var environment = isoPath is null
            ? null
            : new Dictionary<string, string> { ["WBU_ISO_PATH"] = isoPath };
        return _runner.RunAsync(GetPowerShellPath(), arguments, environment, cancellationToken);
    }

    private static string GetPowerShellPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell",
            "v1.0",
            "powershell.exe");
    }
}
