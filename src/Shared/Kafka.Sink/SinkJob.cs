using Kafka.Sink.Serialization.Avro;

namespace Kafka.Sink;

public sealed class SinkJob<T>(T sinkClient, string jobName, KafkaOption kafkaOptions) : IDisposable where T : IDbSinkClient
{
    private readonly SinkStateStore sinkStateStore = new(jobName, kafkaOptions);
    private readonly CdcClient cdcClient = new(jobName, [.. sinkClient.GetCdcTopics()], kafkaOptions);

    public async Task ExecuteCdcAsync(CancellationToken stoppingToken)
    {
        foreach (var consumeResults in cdcClient.CdcPoll(stoppingToken))
        {
            if (consumeResults.Any())
                await sinkClient.DataChangedAsync(jobName, consumeResults, stoppingToken);
        }
    }

    public async Task<bool> ExecuteInitAsync(CancellationToken stoppingToken)
    {
        var initState = await sinkStateStore.GetInitializeState(stoppingToken);
        if (initState is null)
        {
            await InitAsync(stoppingToken);
            return false;
        }

        if (initState.Initializing)
        {
            await InitAsync(
                stoppingToken,
                initState.InitializeLastId,
                DateTimeOffset.FromUnixTimeMilliseconds(initState.StartedAt));
            return false;
        }

        return true;
    }

    private async Task InitAsync(
    CancellationToken stoppingToken,
    string? lastId = null,
    DateTimeOffset? startedAt = null)
    {
        if (stoppingToken.IsCancellationRequested)
            return;

        var initializationStartedAt = startedAt ?? DateTimeOffset.UtcNow;
        var lastProcessedId = lastId;
        while (!stoppingToken.IsCancellationRequested)
        {
            var (nextLastId, reachedEnd) = await sinkClient.InitDataAsync(
                jobName,
                lastProcessedId,
                stoppingToken);

            if (!reachedEnd && nextLastId is null)
                throw new InvalidOperationException("LastId is null when EOF false");

            await sinkStateStore.SetInitializeStateAsync(
                new SinkInitializeState
                {
                    StartedAt = initializationStartedAt.ToUnixTimeMilliseconds(),
                    Initializing = !reachedEnd,
                    InitializeLastId = nextLastId ?? lastId ?? string.Empty
                });

            if (reachedEnd)
                return;

            lastProcessedId = nextLastId;
        }
    }

    public void Dispose() => sinkStateStore.Dispose();
}
