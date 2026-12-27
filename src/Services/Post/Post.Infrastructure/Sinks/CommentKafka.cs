using Avro.Generic;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

public sealed class CommentKafka : DbToKafkaSinkClient<EntityKey, CommentSearch>
{
    private const int BatchSize = 50;
    private readonly string[] cdcTopics;
    private readonly ICommentSearchService searchService;

    public CommentKafka(
        IConfiguration configuration,
        IOptions<KafkaOption> options,
        ICommentSearchService searchService) : base(options)
    {
        this.searchService = searchService;
        cdcTopics = configuration.GetSection("Kafka:CommentCdcTopics").Get<string[]>() ?? [];
    }

    protected override string TopicName => "post.Comments";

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

    internal static IEnumerable<CommentCdcEvent> ExtractRecords(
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

            yield return new CommentCdcEvent
            {
                Id = Convert.ToInt64(record["id"]),
                IsDeleted = after is null || after["deleted_at"] is not null,
                ActionType = before is null ? CommentActionType.Create : CommentActionType.Update
            };
        }
    }

    private async Task ProduceAsync(
        IEnumerable<(EntityKey Key, CommentSearch? Value)> aggregateData,
        CancellationToken cancellationToken) =>
        await Task.WhenAll(aggregateData.Select(item => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, CommentSearch> { Key = item.Key, Value = item.Value! },
            cancellationToken)));
}
