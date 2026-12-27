using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Post.Infrastructure.Sinks;

public sealed class SeriesElsSink(
    IOptions<KafkaOption> options,
    ISeriesSearchService searchService)
    : KafkaSink<EntityKey, SeriesSearch>(nameof(SeriesElsSink), options.Value, batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.Series"];

    protected override async Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, SeriesSearch>> data,
        CancellationToken cancellationToken)
    {
        await searchService.IndexToElsAsync(data.Select(item =>
            (item.Message.Key, (SeriesSearch?)item.Message.Value)));
    }
}
