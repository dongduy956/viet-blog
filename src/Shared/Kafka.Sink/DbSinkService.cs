using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Kafka.Sink;

internal sealed class DbSinkService<TSink>(
    IServiceProvider services,
    IOptions<KafkaOption> options,
    ILogger<DbSinkService<TSink>> logger) : BackgroundService
    where TSink : IDbSinkClient
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        var initializationWorker = RunInitializationWorkerAsync(stoppingToken);
        var cdcWorker = RunCdcWorkerAsync(stoppingToken);
        await Task.WhenAll(initializationWorker, cdcWorker);
    }

    private async Task RunCdcWorkerAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                using var sinkClient = scope.ServiceProvider.GetRequiredService<TSink>();
                using var sinkJob = new SinkJob<TSink>(sinkClient, typeof(TSink).Name, options.Value);
                await sinkJob.ExecuteCdcAsync(stoppingToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, exception.Message);
                await Task.Delay(3000, stoppingToken);
            }
        }
    }

    private async Task RunInitializationWorkerAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                using var sinkClient = scope.ServiceProvider.GetRequiredService<TSink>();
                using var sinkJob = new SinkJob<TSink>(sinkClient, typeof(TSink).Name, options.Value);
                var isDone = await sinkJob.ExecuteInitAsync(stoppingToken);
                if (isDone)
                    break;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, exception.Message);
                await Task.Delay(3000, stoppingToken);
            }
        }
    }
}
