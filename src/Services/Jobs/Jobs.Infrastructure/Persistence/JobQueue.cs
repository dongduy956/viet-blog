using Contracts.Persistence;
using Jobs.Application.Configurations;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Jobs.Infrastructure.Persistence;

public sealed class JobQueue(JobsDbContext db, IOptions<JobsOptions> options) : Repository<JobEntity>(db), IJobQueue, IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<JobEntity?> TryClaimAsync(
        long id,
        JobType jobType,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            var maxAttempts = options.Value.MaxAttempts;
            await Available(now)
                .Where(job =>
                    job.Id == id &&
                    job.JobType == jobType &&
                    job.Attempts >= maxAttempts)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(job => job.Status, JobStatus.Failed)
                    .SetProperty(job => job.Error, "Worker recovery limit reached. Please create a new job.")
                    .SetProperty(job => job.LeaseId, (Guid?)null)
                    .SetProperty(job => job.LeaseExpiresAt, (DateTime?)null)
                    .SetProperty(job => job.CompletedAt, now)
                    .SetProperty(job => job.UpdatedAt, now), cancellationToken);

            var leaseId = Guid.NewGuid();
            var expiresAt = now.AddSeconds(options.Value.LeaseSeconds);
            var preserveCheckpoint = jobType is JobType.Broadcast or JobType.Import;
            var claimed = await Available(now)
                .Where(job =>
                    job.Id == id &&
                    job.JobType == jobType &&
                    job.Attempts < maxAttempts)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(job => job.Status, JobStatus.Processing)
                    .SetProperty(job => job.LeaseId, leaseId)
                    .SetProperty(job => job.LeaseExpiresAt, expiresAt)
                    .SetProperty(job => job.Attempts, job => job.Attempts + 1)
                    .SetProperty(job => job.Progress, job =>
                        preserveCheckpoint ? job.Progress : 0L)
                    .SetProperty(job => job.StartedAt, now)
                    .SetProperty(job => job.UpdatedAt, now)
                    .SetProperty(job => job.FileName, (string?)null)
                    .SetProperty(job => job.FileKey, (string?)null)
                    .SetProperty(job => job.FileSize, (long?)null)
                    .SetProperty(job => job.Error, (string?)null)
                    .SetProperty(job => job.ResultJson, job =>
                        preserveCheckpoint ? job.ResultJson : null), cancellationToken);
            return claimed == 1
                ? await db.Jobs.AsNoTracking().SingleOrDefaultAsync(
                    job =>
                        job.Id == id &&
                        job.JobType == jobType &&
                        job.LeaseId == leaseId &&
                        job.Status == JobStatus.Processing,
                    cancellationToken)
                : null;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<IReadOnlyList<long>> PrefetchJobIdsAsync(
        JobType jobType,
        IEnumerable<long> excluded,
        int count,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var excludedIds = excluded.Distinct().ToArray();

        await gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            var maxAttempts = options.Value.MaxAttempts;
            await Available(now)
                .Where(job => job.JobType == jobType && job.Attempts >= maxAttempts)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(job => job.Status, JobStatus.Failed)
                    .SetProperty(job => job.Error, "Worker recovery limit reached. Please create a new job.")
                    .SetProperty(job => job.LeaseId, (Guid?)null)
                    .SetProperty(job => job.LeaseExpiresAt, (DateTime?)null)
                    .SetProperty(job => job.CompletedAt, now)
                    .SetProperty(job => job.UpdatedAt, now), cancellationToken);

            var candidates = Available(now)
                .Where(job => job.JobType == jobType && job.Attempts < maxAttempts);
            if (excludedIds.Length > 0)
                candidates = candidates.Where(job => !excludedIds.Contains(job.Id));

            return await candidates
                .OrderBy(job => job.ScheduledAt ?? job.CreatedAt)
                .ThenBy(job => job.CreatedAt)
                .ThenBy(job => job.Id)
                .Select(job => job.Id)
                .Take(count)
                .ToListAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<bool> RenewAsync(JobEntity claimed, long progress, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            var expiresAt = now.AddSeconds(options.Value.LeaseSeconds);
            return await Owned(claimed, now).ExecuteUpdateAsync(update => update
                .SetProperty(job => job.LeaseExpiresAt, expiresAt)
                .SetProperty(job => job.Progress, progress)
                .SetProperty(job => job.UpdatedAt, now), cancellationToken) == 1;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<bool> CheckpointAsync(
        JobEntity claimed,
        long progress,
        string resultJson,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            var expiresAt = now.AddSeconds(options.Value.LeaseSeconds);
            return await Owned(claimed, now).ExecuteUpdateAsync(update => update
                .SetProperty(job => job.LeaseExpiresAt, expiresAt)
                .SetProperty(job => job.Progress, progress)
                .SetProperty(job => job.ResultJson, resultJson)
                .SetProperty(job => job.UpdatedAt, now), cancellationToken) == 1;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<bool> CompleteAsync(
        JobEntity claimed,
        long progress,
        string? resultJson,
        CancellationToken cancellationToken,
        string? fileName = null,
        string? fileKey = null,
        long? fileSize = null)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            return await Owned(claimed, now).ExecuteUpdateAsync(update => update
                .SetProperty(job => job.Status, JobStatus.Completed)
                .SetProperty(job => job.Progress, progress)
                .SetProperty(job => job.FileName, fileName)
                .SetProperty(job => job.FileKey, fileKey)
                .SetProperty(job => job.FileSize, fileSize)
                .SetProperty(job => job.ResultJson, resultJson)
                .SetProperty(job => job.CompletedAt, now)
                .SetProperty(job => job.UpdatedAt, now)
                .SetProperty(job => job.LeaseId, (Guid?)null)
                .SetProperty(job => job.LeaseExpiresAt, (DateTime?)null), cancellationToken) == 1;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<bool> FailAsync(
        JobEntity claimed,
        long progress,
        string? resultJson,
        string error,
        CancellationToken cancellationToken,
        string? fileName = null,
        string? fileKey = null,
        long? fileSize = null)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            return await Owned(claimed, now).ExecuteUpdateAsync(update => update
                .SetProperty(job => job.Status, JobStatus.Failed)
                .SetProperty(job => job.Progress, progress)
                .SetProperty(job => job.FileName, fileName)
                .SetProperty(job => job.FileKey, fileKey)
                .SetProperty(job => job.FileSize, fileSize)
                .SetProperty(job => job.ResultJson, resultJson)
                .SetProperty(job => job.Error, error)
                .SetProperty(job => job.CompletedAt, now)
                .SetProperty(job => job.UpdatedAt, now)
                .SetProperty(job => job.LeaseId, (Guid?)null)
                .SetProperty(job => job.LeaseExpiresAt, (DateTime?)null), cancellationToken) == 1;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task FinishAttemptAsync(JobEntity claimed, string? error, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            var status = error == null ? JobStatus.Pending : JobStatus.Failed;
            DateTime? completedAt = error == null ? null : now;
            await Owned(claimed, now).ExecuteUpdateAsync(update => update
                .SetProperty(job => job.Status, status)
                .SetProperty(job => job.Error, error)
                .SetProperty(job => job.CompletedAt, completedAt)
                .SetProperty(job => job.UpdatedAt, now)
                .SetProperty(job => job.LeaseId, (Guid?)null)
                .SetProperty(job => job.LeaseExpiresAt, (DateTime?)null), cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public void Dispose() => gate.Dispose();

    private IQueryable<JobEntity> Available(DateTime now) => DbSet.Where(job =>
        (job.ScheduledAt == null || job.ScheduledAt <= now) &&
        (job.Status == JobStatus.Pending ||
            job.Status == JobStatus.Processing && job.LeaseExpiresAt <= now));

    private IQueryable<JobEntity> Owned(JobEntity claimed, DateTime now) =>
        DbSet.Where(job => job.Id == claimed.Id && job.Status == JobStatus.Processing &&
            job.LeaseId == claimed.LeaseId && job.LeaseExpiresAt > now);
}
