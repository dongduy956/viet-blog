using Contracts.Interfaces;
using Media.Domain.Entities;

namespace Media.Domain.Interfaces;

public interface IMediaFileRepository : IRepository<MediaFileEntity>
{
    Task<(List<MediaFileEntity> Files, long TotalCount)> ListAsync(
        string? before,
        string? after,
        int limit,
        string? search,
        string? mimeType,
        long? uploaderId,
        bool largestFirst = false,
        CancellationToken cancellationToken = default);
}

public interface IFileStorageService
{
    Task<(string StorageKey, string Url)> UploadAsync(string fileName, byte[] content, string mimeType);
    Task DeleteAsync(string storageKey);
}
