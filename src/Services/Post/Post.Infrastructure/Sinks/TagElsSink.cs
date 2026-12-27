using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Post.Infrastructure.Sinks;

public sealed class TagElsSink(
    IOptions<KafkaOption> options,
    ITagSearchService searchService)
    : KafkaSink<EntityKey, TagSearch>(nameof(TagElsSink), options.Value, batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.Tags"];

    protected override async Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, TagSearch>> data,
        CancellationToken cancellationToken)
    {
        await searchService.IndexToElsAsync(data.Select(item =>
            (item.Message.Key, (TagSearch?)item.Message.Value)));
    }
}
