using Contracts.Interfaces;
using Jobs.Domain.Entities;

namespace Jobs.Domain.Interfaces;

public interface IJobQueue : IRepository<JobEntity>
{
    Task<JobEntity?> TryClaimAsync(
        long id,
        JobType jobType,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<long>> PrefetchJobIdsAsync(
        JobType jobType,
        IEnumerable<long> excluded,
        int count,
        CancellationToken cancellationToken);
    Task<bool> RenewAsync(JobEntity claimed, long progress, CancellationToken cancellationToken);
    Task<bool> CheckpointAsync(
        JobEntity claimed,
        long progress,
        string resultJson,
        CancellationToken cancellationToken);
    Task<bool> CompleteAsync(
        JobEntity claimed,
        long progress,
        string? resultJson,
        CancellationToken cancellationToken,
        string? fileName = null,
        string? fileKey = null,
        long? fileSize = null);
    Task<bool> FailAsync(
        JobEntity claimed,
        long progress,
        string? resultJson,
        string error,
        CancellationToken cancellationToken,
        string? fileName = null,
        string? fileKey = null,
        long? fileSize = null);
    Task FinishAttemptAsync(JobEntity claimed, string? error, CancellationToken cancellationToken);
}
