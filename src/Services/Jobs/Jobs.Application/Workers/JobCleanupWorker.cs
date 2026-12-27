using CronJob;
using Jobs.Application.Interfaces;

namespace Jobs.Application.Workers;

public sealed class JobCleanupWorker(IJobService service) : ICronJob
{
    public Task ExecuteAsync(CancellationToken cancellationToken) =>
        service.CleanupAsync(cancellationToken);
}
