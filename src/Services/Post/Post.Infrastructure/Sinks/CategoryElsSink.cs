using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Post.Infrastructure.Sinks;

public sealed class CategoryElsSink(
    IOptions<KafkaOption> options,
    ICategorySearchService searchService)
    : KafkaSink<EntityKey, CategorySearch>(nameof(CategoryElsSink), options.Value, batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.Categories"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, CategorySearch>> data,
        CancellationToken cancellationToken) =>
        searchService.IndexToElsAsync(data.Select(item =>
            (item.Message.Key, (CategorySearch?)item.Message.Value)));
}
