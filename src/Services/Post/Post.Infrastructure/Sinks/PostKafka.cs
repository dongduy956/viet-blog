using Avro.Generic;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Post.Infrastructure.Sinks;

public sealed class PostKafka : DbToKafkaSinkClient<EntityKey, PostSearch>
{
    private const int BatchSize = 50;
    private readonly string[] cdcTopics;
    private readonly IPostSearchService searchService;

    public PostKafka(IConfiguration configuration, IOptions<KafkaOption> options, IPostSearchService searchService) : base(options)
    {
        this.searchService = searchService;
        cdcTopics = configuration.GetSection("Kafka:CdcTopics").Get<string[]>() ?? [];
    }

    protected override string TopicName => "post.Posts";
    public override IEnumerable<string> GetCdcTopics() => cdcTopics;

    protected override async Task Impl_DataChangedAsync(string jobName, IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems, CancellationToken cancellationToken)
    {
        var aggregate = await searchService.GetAggregateDataAsync(ExtractRecords(cdcItems).ToArray());
        await Task.WhenAll(aggregate.Select(item => Producer.ProduceAsync(TopicName,
            new Message<EntityKey, PostSearch> { Key = item.Key, Value = item.Value! }, cancellationToken)));
    }

    protected override async Task<(string? LastId, bool Eof)> Impl_InitDataAsync(string jobName, string? lastId, CancellationToken cancellationToken)
    {
        var aggregate = (await searchService.GetAggregateDataAsync(string.IsNullOrEmpty(lastId) ? null : long.Parse(lastId), BatchSize)).ToArray();
        if (aggregate.Length == 0) return (lastId, true);
        await Task.WhenAll(aggregate.Select(item => Producer.ProduceAsync(TopicName,
            new Message<EntityKey, PostSearch> { Key = item.Key, Value = item.Value! }, cancellationToken)));
        var nextLastId = aggregate.MinBy(item => item.Key.Id).Key.Id;
        return (nextLastId.ToString(), aggregate.Length < BatchSize);
    }

    internal static IEnumerable<PostCdcEvent> ExtractRecords(IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> data)
    {
        foreach (var item in data)
        {
            if (item.Message.Value is null) continue;
            var before = item.Message.Value["before"] as GenericRecord;
            var after = item.Message.Value["after"] as GenericRecord;
            var record = after ?? before;
            if (record is null) continue;
            var topic = item.Topic;
            if (topic.EndsWith(".posts", StringComparison.OrdinalIgnoreCase))
                yield return new PostCdcEvent { PostId = Convert.ToInt64(record["id"]), IsDeleted = after is null || after["deleted_at"] is not null };
            else if (topic.EndsWith(".post_tags", StringComparison.OrdinalIgnoreCase)
                     || topic.EndsWith(".post_series", StringComparison.OrdinalIgnoreCase)
                     || topic.EndsWith(".saved_posts", StringComparison.OrdinalIgnoreCase)
                     || topic.EndsWith(".post_views", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var postId in new[] { before, after }.Where(value => value is not null)
                             .Select(value => Convert.ToInt64(value!["post_id"])).Distinct())
                    yield return new PostCdcEvent { PostId = postId };
            }
            else if (topic.EndsWith(".categories", StringComparison.OrdinalIgnoreCase))
                yield return new PostCdcEvent { CategoryId = Convert.ToInt64(record["id"]) };
            else if (topic.EndsWith(".tags", StringComparison.OrdinalIgnoreCase))
                yield return new PostCdcEvent { TagId = Convert.ToInt64(record["id"]) };
            else if (topic.EndsWith(".series", StringComparison.OrdinalIgnoreCase))
                yield return new PostCdcEvent { SeriesId = Convert.ToInt64(record["id"]) };
        }
    }
}
