using Jobs.Domain.Entities;

namespace Jobs.Domain.Interfaces;

public interface IImportUploadRepository
{
    Task AddAsync(ImportUploadEntity upload, CancellationToken cancellationToken = default);
    Task<ImportUploadEntity?> FindOwnedAsync(
        long id,
        long requestedBy,
        CancellationToken cancellationToken = default);
    Task<bool> TouchOwnedAsync(
        long id,
        long requestedBy,
        DateTime updatedAt,
        CancellationToken cancellationToken = default);
    Task<long?> FindAttachedJobIdAsync(
        long id,
        long requestedBy,
        CancellationToken cancellationToken = default);
    Task<bool> TryAttachJobAsync(
        long id,
        long requestedBy,
        long jobId,
        DateTime updatedAt,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ImportUploadEntity>> FindExpiredUnattachedBatchAsync(
        DateTime updatedBefore,
        long afterId,
        int batchSize,
        CancellationToken cancellationToken = default);
    Task<bool> DeleteExpiredUnattachedAsync(
        long id,
        DateTime updatedBefore,
        CancellationToken cancellationToken = default);
}
