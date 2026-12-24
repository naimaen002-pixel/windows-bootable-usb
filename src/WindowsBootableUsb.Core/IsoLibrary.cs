using System.Text.Json;

namespace WindowsBootableUsb.Core;

public sealed class IsoLibrary
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };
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

    public async Task<IsoImage> AddAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("An ISO file path is required.", nameof(filePath));
        }

        var fullPath = Path.GetFullPath(filePath);
        if (!string.Equals(Path.GetExtension(fullPath), ".iso", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Only ISO files can be added to the library.", nameof(filePath));
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var images = await LoadUnsafeAsync(cancellationToken);
            var existing = images.FirstOrDefault(image =>
                string.Equals(image.FilePath, fullPath, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                return existing;
            }

            var file = new FileInfo(fullPath);
            if (!file.Exists)
            {
                throw new FileNotFoundException("The selected ISO file does not exist.", fullPath);
            }

            var image = new IsoImage
            {
                Id = Guid.NewGuid(),
                Name = Path.GetFileNameWithoutExtension(fullPath),
                FilePath = fullPath,
                SizeBytes = file.Length,
                AddedAtUtc = DateTimeOffset.UtcNow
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
