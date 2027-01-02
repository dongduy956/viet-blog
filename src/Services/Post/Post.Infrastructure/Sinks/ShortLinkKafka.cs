using Avro.Generic;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Post.Infrastructure.Sinks;

public sealed class ShortLinkKafka : DbToKafkaSinkClient<EntityKey, ShortLinkSearch>
{
    private const int BatchSize = 50;

    /// <summary>What decides the name of an author. A sign-in changes a user as well, but none of these.</summary>
    private static readonly string[] AuthorNameColumns = ["display_name", "username", "is_active", "deleted_at"];

    private readonly string[] cdcTopics;
    private readonly IShortLinkSearchService searchService;

    public ShortLinkKafka(
        IConfiguration configuration,
        IOptions<KafkaOption> options,
        IShortLinkSearchService searchService) : base(options)
    {
        this.searchService = searchService;
        cdcTopics = configuration.GetSection("Kafka:ShortLinkCdcTopics").Get<string[]>() ?? [];
    }

    protected override string TopicName => "post.ShortLinks";
    public override IEnumerable<string> GetCdcTopics() => cdcTopics;

    protected override async Task Impl_DataChangedAsync(
        string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
        CancellationToken cancellationToken)
    {
        var aggregateData = await searchService.GetAggregateDataAsync(ExtractRecords(cdcItems).ToArray());
        await ProduceAsync(aggregateData, cancellationToken);
    }

    protected override async Task<(string? LastId, bool Eof)> Impl_InitDataAsync(
        string jobName,
        string? lastId,
        CancellationToken cancellationToken)
    {
        var aggregateData = (await searchService.GetAggregateDataAsync(
            string.IsNullOrEmpty(lastId) ? null : long.Parse(lastId),
            BatchSize)).ToArray();
        if (aggregateData.Length == 0)
            return (lastId, true);

        await ProduceAsync(aggregateData, cancellationToken);
        var nextLastId = aggregateData.MinBy(item => item.Key.Id).Key.Id;
        return (nextLastId.ToString(), aggregateData.Length < BatchSize);
    }

    internal static IEnumerable<ShortLinkCdcEvent> ExtractRecords(
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> data)
    {
        foreach (var item in data)
        {
            if (item.Message.Value is null)
                continue;

            var before = item.Message.Value["before"] as GenericRecord;
            var after = item.Message.Value["after"] as GenericRecord;
            var record = after ?? before;
            if (record is null)
                continue;

            var id = Convert.ToInt64(record["id"]);
            if (item.Topic.EndsWith(".short_links", StringComparison.OrdinalIgnoreCase))
                yield return new ShortLinkCdcEvent
                {
                    LinkId = id,
                    ActionType = item.Message.Value["op"] as string == "c"
                        ? ShortLinkActionType.Create
                        : ShortLinkActionType.Update
                };
            else if (item.Topic.EndsWith(".posts", StringComparison.OrdinalIgnoreCase))
                yield return new ShortLinkCdcEvent { PostId = id };
            else if (item.Topic.EndsWith(".users", StringComparison.OrdinalIgnoreCase) &&
                     (before is null || after is null ||
                      AuthorNameColumns.Any(column => !Equals(before[column], after[column]))))
                yield return new ShortLinkCdcEvent { AuthorId = id };
        }
    }

    private async Task ProduceAsync(
        IEnumerable<(EntityKey Key, ShortLinkSearch? Value)> aggregateData,
        CancellationToken cancellationToken) =>
        await Task.WhenAll(aggregateData.Select(item => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, ShortLinkSearch> { Key = item.Key, Value = item.Value! },
            cancellationToken)));
}
