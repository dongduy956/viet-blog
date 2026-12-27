using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Jobs.Infrastructure.Persistence;

public sealed class ImportUploadRepository(JobsDbContext db) : IImportUploadRepository
{
    public async Task AddAsync(
        ImportUploadEntity upload,
        CancellationToken cancellationToken = default) =>
        await db.ImportUploads.AddAsync(upload, cancellationToken);

    public Task<ImportUploadEntity?> FindOwnedAsync(
        long id,
        long requestedBy,
        CancellationToken cancellationToken = default) =>
        db.ImportUploads.SingleOrDefaultAsync(
            upload => upload.Id == id && upload.RequestedBy == requestedBy,
            cancellationToken);

    public async Task<bool> TouchOwnedAsync(
        long id,
        long requestedBy,
        DateTime updatedAt,
        CancellationToken cancellationToken = default) =>
        await db.ImportUploads
            .Where(upload => upload.Id == id && upload.RequestedBy == requestedBy)
            .ExecuteUpdateAsync(update => update
                .SetProperty(upload => upload.UpdatedAt, updatedAt), cancellationToken) == 1;

    public Task<long?> FindAttachedJobIdAsync(
        long id,
        long requestedBy,
        CancellationToken cancellationToken = default) =>
        db.ImportUploads.AsNoTracking()
            .Where(upload => upload.Id == id && upload.RequestedBy == requestedBy)
            .Select(upload => upload.JobId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> TryAttachJobAsync(
        long id,
        long requestedBy,
        long jobId,
        DateTime updatedAt,
        CancellationToken cancellationToken = default) =>
        await db.ImportUploads
            .Where(upload => upload.Id == id &&
                upload.RequestedBy == requestedBy &&
                upload.Status == ImportUploadStatus.Sealed &&
                upload.JobId == null)
            .ExecuteUpdateAsync(update => update
                .SetProperty(upload => upload.JobId, jobId)
                .SetProperty(upload => upload.UpdatedAt, updatedAt), cancellationToken) == 1;

    public async Task<IReadOnlyList<ImportUploadEntity>> FindExpiredUnattachedBatchAsync(
        DateTime updatedBefore,
        long afterId,
        int batchSize,
        CancellationToken cancellationToken = default) =>
        await db.ImportUploads.AsNoTracking()
            .Where(upload => upload.JobId == null && upload.UpdatedAt <= updatedBefore && upload.Id > afterId)
            .OrderBy(upload => upload.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

    public async Task<bool> DeleteExpiredUnattachedAsync(
        long id,
        DateTime updatedBefore,
        CancellationToken cancellationToken = default) =>
        await db.ImportUploads
            .Where(upload => upload.Id == id && upload.JobId == null && upload.UpdatedAt <= updatedBefore)
            .ExecuteDeleteAsync(cancellationToken) == 1;
}
