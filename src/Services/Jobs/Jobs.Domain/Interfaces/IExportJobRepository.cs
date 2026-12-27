using Contracts.Interfaces;
using Jobs.Domain.Entities;

namespace Jobs.Domain.Interfaces;

public interface IExportJobRepository : IRepository<JobEntity>
{
    Task<JobEntity?> FindBroadcastAsync(
        long id,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JobEntity>> ListBroadcastsAsync(
        BroadcastJobQuery query,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<long, JobEntity>> FindBroadcastsAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken = default);
    Task<JobEntity?> FindOwnedAsync(long id, long userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<long, JobEntity>> FindOwnedAsync(
        long userId,
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JobEntity>> ListOwnedTransfersAsync(
        long userId,
        int limit,
        DateTime? beforeCreatedAt,
        long beforeId,
        CancellationToken cancellationToken = default);

    Task<int> DeleteExpiredAsync(
    IReadOnlyCollection<long> ids,
    DateTime completedBefore,
    CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobEntity>> FindExpiredBatchAsync(
        DateTime completedBefore,
        long afterId,
        int batchSize,
        CancellationToken cancellationToken = default);
}

public sealed record BroadcastJobQuery(
    int Limit,
    long? JobId,
    JobStatus? Status,
    bool? IsScheduled,
    DateTime? CreatedAtFrom,
    DateTime? CreatedAtTo,
    DateTime? CursorCreatedAt,
    long CursorId,
    bool Before);
