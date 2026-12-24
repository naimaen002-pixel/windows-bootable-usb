using System.Text.Json;
using System.Text.Json.Serialization;

namespace WindowsBootableUsb.Core;

public sealed class IsoLibrary
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public IsoLibrary(string filePath)
    {
        _filePath = Path.GetFullPath(filePath);
    }

    public async Task<IReadOnlyList<IsoImage>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var images = await LoadUnsafeAsync(cancellationToken);
            return images.OrderByDescending(image => image.AddedAtUtc).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IsoImage> AddAsync(string sourcePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            throw new ArgumentException("A source path is required.", nameof(sourcePath));
        }

        var fullPath = Path.GetFullPath(sourcePath);
        IsoSourceType sourceType;
        string name;
        long sizeBytes;

        if (File.Exists(fullPath))
        {
            if (!string.Equals(Path.GetExtension(fullPath), ".iso", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Only ISO files can be added as files.", nameof(sourcePath));
            }

            sourceType = IsoSourceType.IsoFile;
            name = Path.GetFileNameWithoutExtension(fullPath);
            sizeBytes = new FileInfo(fullPath).Length;
        }
        else if (Directory.Exists(fullPath))
        {
            sourceType = IsoSourceType.WindowsFolder;
            name = new DirectoryInfo(fullPath).Name;
            if (!File.Exists(Path.Combine(fullPath, "bootmgr")) ||
                !Directory.Exists(Path.Combine(fullPath, "sources")))
            {
                throw new InvalidDataException("پوشه انتخاب‌شده محتوای کامل ویندوز نیست.");
            }

            sizeBytes = await Task.Run(() => CalculateDirectorySize(fullPath), cancellationToken);
        }
        else
        {
            throw new FileNotFoundException("منبع انتخاب‌شده وجود ندارد.", fullPath);
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var images = await LoadUnsafeAsync(cancellationToken);
            var existing = images.FirstOrDefault(image =>
                string.Equals(image.FilePath, fullPath, StringComparison.OrdinalIgnoreCase) &&
                image.SourceType == sourceType);
            if (existing is not null)
            {
                return existing;
            }

            var image = new IsoImage
            {
                Id = Guid.NewGuid(),
                Name = name,
                FilePath = fullPath,
                SizeBytes = sizeBytes,
                AddedAtUtc = DateTimeOffset.UtcNow,
                SourceType = sourceType
            };
            images.Add(image);
            await SaveUnsafeAsync(images, cancellationToken);
            return image;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var images = await LoadUnsafeAsync(cancellationToken);
            var image = images.FirstOrDefault(item => item.Id == id);
            if (image is null)
            {
                return false;
            }

            images.Remove(image);
            await SaveUnsafeAsync(images, cancellationToken);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static long CalculateDirectorySize(string path)
    {
        long total = 0;
        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            total += new FileInfo(file).Length;
        }

        return total;
    }

    private async Task<List<IsoImage>> LoadUnsafeAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        var json = await File.ReadAllTextAsync(_filePath, cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        return JsonSerializer.Deserialize<List<IsoImage>>(json, SerializerOptions) ?? [];
    }

    private async Task SaveUnsafeAsync(IReadOnlyCollection<IsoImage> images, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            var json = JsonSerializer.Serialize(images, SerializerOptions);
            await File.WriteAllTextAsync(temporaryPath, json, cancellationToken);
            File.Move(temporaryPath, _filePath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
