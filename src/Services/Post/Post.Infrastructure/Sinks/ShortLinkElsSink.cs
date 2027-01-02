using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Post.Infrastructure.Sinks;

public sealed class ShortLinkElsSink(
    IOptions<KafkaOption> options,
    IShortLinkSearchService searchService)
    : KafkaSink<EntityKey, ShortLinkSearch>(nameof(ShortLinkElsSink), options.Value, batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.ShortLinks"];

    protected override async Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, ShortLinkSearch>> data,
        CancellationToken cancellationToken)
    {
        await searchService.IndexToElsAsync(data.Select(item =>
            (item.Message.Key, (ShortLinkSearch?)item.Message.Value)));
    }
}
