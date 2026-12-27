using Jobs.Infrastructure.Sinks.Avro;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Jobs.Infrastructure.Sinks;

public sealed class BroadcastJobElsSink(
    IOptions<KafkaOption> options,
    BroadcastJobSearchService searchService)
    : KafkaSink<EntityKey, BroadcastJob>(
        nameof(BroadcastJobElsSink),
        options.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["jobs.BroadcastJobs"];

    protected override async Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, BroadcastJob>> data,
        CancellationToken cancellationToken)
    {
        await searchService.IndexToElsAsync(data.Select(item =>
            (item.Message.Key, (BroadcastJob?)item.Message.Value)));
    }
}
