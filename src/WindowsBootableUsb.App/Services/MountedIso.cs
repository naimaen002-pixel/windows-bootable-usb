namespace WindowsBootableUsb.App.Services;

public sealed class MountedIso : IAsyncDisposable
{
    private readonly Func<CancellationToken, Task> _dismount;

    public MountedIso(string rootPath, Func<CancellationToken, Task> dismount)
    {
        RootPath = rootPath;
        _dismount = dismount;
    }

    public string RootPath { get; }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _dismount(CancellationToken.None);
        }
        catch
        {
        }
    }
}
