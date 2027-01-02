using Media.Domain.Interfaces;

namespace Media.Infrastructure.Services;

public class LocalFileStorageService
{
    public const string Provider = "local";

    private static readonly IReadOnlyDictionary<string, string> ExtensionsByMimeType =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/webp"] = ".webp",
            ["image/gif"] = ".gif",
            ["application/pdf"] = ".pdf"
        };

    private readonly string _basePath;
    private readonly string _baseUrl;

    public LocalFileStorageService(string basePath, string baseUrl)
    {
        _basePath = basePath;
        _baseUrl = baseUrl;
        if (!Directory.Exists(_basePath)) Directory.CreateDirectory(_basePath);
    }

    public async Task<StoredFile> UploadAsync(byte[] content, string mimeType, CancellationToken cancellationToken)
    {
        if (!ExtensionsByMimeType.TryGetValue(mimeType.Trim(), out var extension))
            throw new ArgumentException("Unsupported file type", nameof(mimeType));

        var storageKey = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(_basePath, storageKey);

        await File.WriteAllBytesAsync(fullPath, content, cancellationToken);

        return new StoredFile(Provider, storageKey, $"{_baseUrl}/{storageKey}");
    }

    public void Delete(string storageKey)
    {
        var fullPath = Path.Combine(_basePath, storageKey);
        if (File.Exists(fullPath)) File.Delete(fullPath);
    }
}

