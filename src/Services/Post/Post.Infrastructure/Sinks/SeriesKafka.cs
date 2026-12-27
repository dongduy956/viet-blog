using Avro.Generic;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Post.Infrastructure.Sinks;

public sealed class SeriesKafka : DbToKafkaSinkClient<EntityKey, SeriesSearch>
{
    private const int BatchSize = 50;
    private readonly string[] cdcTopics;
    private readonly ISeriesSearchService searchService;

    public SeriesKafka(
        IConfiguration configuration,
        IOptions<KafkaOption> options,
        ISeriesSearchService searchService) : base(options)
    {
        this.searchService = searchService;
        cdcTopics = configuration.GetSection("Kafka:SeriesCdcTopics").Get<string[]>() ?? [];
    }

    protected override string TopicName => "post.Series";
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

    internal static IEnumerable<SeriesCdcEvent> ExtractRecords(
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

            var updates = new List<SeriesUpdateEvent>();
            if (before is not null && after is not null)
            {
                AddUpdate(updates, "Title", before["title"], after["title"]);
                AddUpdate(updates, "Slug", before["slug"], after["slug"]);
                AddUpdate(updates, "Description", before["description"], after["description"]);
                AddUpdate(updates, "CoverMediaId", before["cover_media_id"], after["cover_media_id"]);
                AddUpdate(updates, "IsActive", before["is_active"], after["is_active"]);
            }

            yield return new SeriesCdcEvent
            {
                Id = Convert.ToInt64(record["id"]),
                IsDeleted = after is null || after["deleted_at"] is not null,
                Updates = updates,
                ActionType = before is null ? SeriesActionType.Create : SeriesActionType.Update
            };
        }
    }

    private async Task ProduceAsync(
        IEnumerable<(EntityKey Key, SeriesSearch? Value)> aggregateData,
        CancellationToken cancellationToken) =>
        await Task.WhenAll(aggregateData.Select(item => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, SeriesSearch> { Key = item.Key, Value = item.Value! },
            cancellationToken)));

    private static void AddUpdate(
        ICollection<SeriesUpdateEvent> updates,
        string field,
        object? before,
        object? after)
    {
        var beforeValue = Convert.ToString(before, System.Globalization.CultureInfo.InvariantCulture);
        var afterValue = Convert.ToString(after, System.Globalization.CultureInfo.InvariantCulture);
        if (beforeValue == afterValue)
            return;

        updates.Add(new SeriesUpdateEvent { Field = field, Before = beforeValue, After = afterValue });
    }
}
