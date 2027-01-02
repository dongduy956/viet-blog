namespace Media.Domain.Interfaces;

public record StoredFile(string Provider, string StorageKey, string Url, int? Width = null, int? Height = null);

public interface IFileStorageService
{
    Task<StoredFile> UploadAsync(
        string fileName, byte[] content, string mimeType, CancellationToken cancellationToken = default);
    Task DeleteAsync(string provider, string storageKey, CancellationToken cancellationToken = default);
}

/// <param name="fileRejected">True when the file itself is not acceptable, false when the storage has a problem.</param>
public sealed class StorageException(string message, bool fileRejected, Exception? innerException = null)
    : Exception(message, innerException)
{
    public bool FileRejected => fileRejected;
}
