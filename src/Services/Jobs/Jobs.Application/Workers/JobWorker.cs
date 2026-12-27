using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jobs.Application.Workers;

public sealed class JobWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<JobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        await Task.WhenAll(Enum.GetValues<JobType>().Select(type => RunLaneAsync(type, stoppingToken)));
    }

    private async Task RunLaneAsync(JobType jobType, CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetServices<IJobProcessor>()
            .SingleOrDefault(candidate => candidate.JobType == jobType);
        if (processor == null)
        {
            logger.LogError("No processor is registered for job type {JobType}", jobType);
            return;
        }

        try
        {
            await processor.RunAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            logger.LogError(exception, "Job processor lane {JobType} stopped unexpectedly", jobType);
            throw;
        }
    }
}
