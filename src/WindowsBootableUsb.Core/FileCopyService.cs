using System.Diagnostics;

namespace WindowsBootableUsb.Core;

public sealed class FileCopyService
{
    private const int BufferSize = 8 * 1024 * 1024;
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(200);

    public async Task CopyFilesAsync(
        IReadOnlyList<IsoFileEntry> files,
        string sourceRoot,
        string targetRoot,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        var totalBytes = files.Sum(file => file.SizeBytes);
        long copiedBytes = 0;
        var buffer = new byte[BufferSize];
        var stopwatch = Stopwatch.StartNew();
        var lastReport = TimeSpan.Zero;

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourcePath = GetSafePath(sourceRoot, file.RelativePath);
            var targetPath = GetSafePath(targetRoot, file.RelativePath);
            var targetDirectory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(targetDirectory))
            {
                Directory.CreateDirectory(targetDirectory);
            }

            await using var source = new FileStream(
                sourcePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            await using var target = new FileStream(
                targetPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous);

            while (true)
            {
                var read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                if (read == 0)
                {
                    break;
                }

                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                copiedBytes += read;
                if (totalBytes > 0 &&
                    (stopwatch.Elapsed - lastReport >= ProgressInterval || copiedBytes == totalBytes))
                {
                    progress?.Report(Math.Min(100, copiedBytes * 100d / totalBytes));
                    lastReport = stopwatch.Elapsed;
                }
            }
        }

        progress?.Report(100);
    }

    public void VerifyFiles(IReadOnlyList<IsoFileEntry> files, string targetRoot)
    {
        ArgumentNullException.ThrowIfNull(files);
        foreach (var file in files)
        {
            var targetPath = GetSafePath(targetRoot, file.RelativePath);
            if (!File.Exists(targetPath) || new FileInfo(targetPath).Length != file.SizeBytes)
            {
                throw new InvalidOperationException($"فایل {file.RelativePath} بعد از کپی تأیید نشد.");
            }
        }
    }

    private static string GetSafePath(string root, string relativePath)
    {
        var fullRoot = Path.GetFullPath(root);
        var fullPath = Path.GetFullPath(Path.Combine(fullRoot, relativePath));
        var rootWithSeparator = fullRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                                Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("مسیر فایل در ISO معتبر نیست.");
        }

        return fullPath;
    }
}
