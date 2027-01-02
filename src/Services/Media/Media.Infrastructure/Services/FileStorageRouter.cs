using Media.Domain.Interfaces;
using Media.Infrastructure.Configurations;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure.Services;

/// <summary>New files go to the CDN when it is configured. Existing files are deleted from wherever they were saved.</summary>
public class FileStorageRouter(
    IOptions<StorageOptions> options,
    CloudinaryFileStorageService cloudinary) : IFileStorageService
{
    private readonly LocalFileStorageService local =
        new(options.Value.ResolveLocalPath(), options.Value.BaseUrl);

    public Task<StoredFile> UploadAsync(
        string fileName, byte[] content, string mimeType, CancellationToken cancellationToken = default) =>
        options.Value.Cloudinary.IsEnabled
            ? cloudinary.UploadAsync(content, mimeType, cancellationToken)
            : local.UploadAsync(content, mimeType, cancellationToken);

    public Task DeleteAsync(string provider, string storageKey, CancellationToken cancellationToken = default)
    {
        if (provider == LocalFileStorageService.Provider)
        {
            local.Delete(storageKey);
            return Task.CompletedTask;
        }

        if (provider == CloudinaryFileStorageService.Provider && options.Value.Cloudinary.IsEnabled)
            return cloudinary.DeleteAsync(storageKey, cancellationToken);

        throw new StorageException($"Storage '{provider}' is not configured", fileRejected: false);
    }
}
