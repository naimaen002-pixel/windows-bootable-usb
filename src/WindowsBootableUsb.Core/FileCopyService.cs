namespace WindowsBootableUsb.Core;

public sealed class FileCopyService
{
    private const int BufferSize = 1024 * 1024;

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
                progress?.Report(totalBytes == 0 ? 100 : Math.Min(100, copiedBytes * 100d / totalBytes));
            }
        }

        progress?.Report(100);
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
