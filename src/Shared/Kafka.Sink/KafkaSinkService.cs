using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kafka.Sink;

internal sealed class KafkaSinkService<TSink, TKey, TValue> : BackgroundService
    where TSink : KafkaSink<TKey, TValue>
{
    private readonly IServiceProvider serviceProvider;
    private readonly ILogger logger;

    public KafkaSinkService(
        ILogger<KafkaSinkService<TSink, TKey, TValue>> logger,
        IServiceProvider serviceProvider)
    {
        this.serviceProvider = serviceProvider;
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = serviceProvider.CreateAsyncScope();
                var sink = scope.ServiceProvider.GetRequiredService<TSink>();
                await sink.ExecuteAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, exception.Message);
                await Task.Delay(3000, stoppingToken);
            }
        }
    }
}
