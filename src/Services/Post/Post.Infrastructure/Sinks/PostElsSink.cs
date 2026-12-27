using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Post.Infrastructure.Sinks;

public sealed class PostElsSink : KafkaSink<EntityKey, PostSearch>
{
    private readonly IPostSearchService searchService;

    public PostElsSink(IOptions<KafkaOption> options, IPostSearchService searchService)
        : base(nameof(PostElsSink), options.Value, batchSize: 600) => this.searchService = searchService;

    protected override IEnumerable<string> TopicNames => ["post.Posts"];

    protected override Task ConsumeAsync(IEnumerable<ConsumeResult<EntityKey, PostSearch>> data, CancellationToken cancellationToken) =>
        searchService.IndexToElsAsync(data.Select(item => (item.Message.Key, (PostSearch?)item.Message.Value)));
}
