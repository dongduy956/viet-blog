using Contracts.Persistence;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Jobs.Infrastructure.Persistence;

public sealed class ExportJobRepository(JobsDbContext db) : Repository<JobEntity>(db), IExportJobRepository
{
    public Task<JobEntity?> FindBroadcastAsync(
        long id,
        CancellationToken cancellationToken = default) =>
        db.Jobs.AsNoTracking().SingleOrDefaultAsync(
            job => job.Id == id && job.JobType == JobType.Broadcast,
            cancellationToken);

    public async Task<IReadOnlyList<JobEntity>> ListBroadcastsAsync(
        BroadcastJobQuery query,
        CancellationToken cancellationToken = default)
    {
        var jobs = db.Jobs.AsNoTracking()
            .Where(job => job.JobType == JobType.Broadcast);

        if (query.JobId.HasValue)
            jobs = jobs.Where(job => job.Id == query.JobId.Value);
        if (query.Status.HasValue)
            jobs = jobs.Where(job => job.Status == query.Status.Value);
        if (query.IsScheduled.HasValue)
            jobs = query.IsScheduled.Value
                ? jobs.Where(job => job.ScheduledAt != null)
                : jobs.Where(job => job.ScheduledAt == null);
        if (query.CreatedAtFrom.HasValue)
            jobs = jobs.Where(job => job.CreatedAt >= query.CreatedAtFrom.Value);
        if (query.CreatedAtTo.HasValue)
            jobs = jobs.Where(job => job.CreatedAt <= query.CreatedAtTo.Value);

        if (query.CursorCreatedAt.HasValue)
        {
            var cursorCreatedAt = query.CursorCreatedAt.Value;
            jobs = query.Before
                ? jobs.Where(job => job.CreatedAt > cursorCreatedAt ||
                    job.CreatedAt == cursorCreatedAt && job.Id > query.CursorId)
                : jobs.Where(job => job.CreatedAt < cursorCreatedAt ||
                    job.CreatedAt == cursorCreatedAt && job.Id < query.CursorId);
        }

        jobs = query.Before
            ? jobs.OrderBy(job => job.CreatedAt).ThenBy(job => job.Id)
            : jobs.OrderByDescending(job => job.CreatedAt).ThenByDescending(job => job.Id);

        return await jobs.Take(query.Limit + 1).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<long, JobEntity>> FindBroadcastsAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken = default)
    {
        return await db.Jobs.AsNoTracking()
            .Where(job => job.JobType == JobType.Broadcast && ids.Contains(job.Id))
            .ToDictionaryAsync(job => job.Id, cancellationToken);
    }

    public async Task<JobEntity?> FindOwnedAsync(
        long id, long userId, CancellationToken cancellationToken = default)
    {
        return await db.Jobs.AsNoTracking()
            .SingleOrDefaultAsync(job => job.Id == id && job.RequestedBy == userId, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<long, JobEntity>> FindOwnedAsync(
        long userId,
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken = default)
    {
        return await db.Jobs.AsNoTracking()
            .Where(job => job.RequestedBy == userId && ids.Contains(job.Id))
            .ToDictionaryAsync(job => job.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<JobEntity>> ListOwnedTransfersAsync(
        long userId,
        int limit,
        DateTime? beforeCreatedAt,
        long beforeId,
        CancellationToken cancellationToken = default)
    {
        var jobs = db.Jobs.AsNoTracking()
            .Where(job => job.RequestedBy == userId &&
                (job.JobType == JobType.Export || job.JobType == JobType.Import));

        if (beforeCreatedAt.HasValue)
        {
            var cursorCreatedAt = beforeCreatedAt.Value;
            jobs = jobs.Where(job =>
                job.CreatedAt < cursorCreatedAt ||
                job.CreatedAt == cursorCreatedAt && job.Id < beforeId);
        }

        return await jobs
            .OrderByDescending(job => job.CreatedAt)
            .ThenByDescending(job => job.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<JobEntity>> FindExpiredBatchAsync(
        DateTime completedBefore,
        long afterId,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        return await Expired(completedBefore)
            .AsNoTracking()
            .Where(job => job.Id > afterId)
            .OrderBy(job => job.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> DeleteExpiredAsync(
        IReadOnlyCollection<long> ids,
        DateTime completedBefore,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0) return 0;

        return await Expired(completedBefore)
            .Where(job => ids.Contains(job.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }

    private IQueryable<JobEntity> Expired(DateTime completedBefore) => db.Jobs.Where(job =>
        (job.Status == JobStatus.Completed || job.Status == JobStatus.Failed || job.Status == JobStatus.Cancelled) &&
        job.CompletedAt != null && job.CompletedAt <= completedBefore);
}
