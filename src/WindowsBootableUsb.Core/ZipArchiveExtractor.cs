using System.IO.Compression;

namespace WindowsBootableUsb.Core;

public sealed class ZipArchiveExtractor
{
    private const int BufferSize = 1024 * 1024;

    public async Task ExtractAsync(
        string archivePath,
        string destinationFolder,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(destinationFolder);
        using var archive = ZipFile.OpenRead(archivePath);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePath = entry.FullName
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);
            if (string.IsNullOrWhiteSpace(relativePath.Trim(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar)))
            {
                continue;
            }

            var targetPath = GetSafePath(destinationFolder, relativePath);
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal) ||
                entry.FullName.EndsWith("\\", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(targetPath);
                continue;
            }

            var targetDirectory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(targetDirectory))
            {
                Directory.CreateDirectory(targetDirectory);
            }

            await using var input = entry.Open();
            await using var output = new FileStream(
                targetPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous);
            await input.CopyToAsync(output, BufferSize, cancellationToken);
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
            throw new InvalidOperationException("مسیر فایل داخل آرشیو معتبر نیست.");
        }

        return fullPath;
    }
}
