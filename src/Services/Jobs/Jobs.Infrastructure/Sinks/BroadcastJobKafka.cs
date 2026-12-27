using Avro.Generic;
using Jobs.Domain.Entities;
using Jobs.Infrastructure.Sinks.Avro;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Jobs.Infrastructure.Sinks;

public sealed class BroadcastJobKafka : DbToKafkaSinkClient<EntityKey, BroadcastJob>
{
    private const int BatchSize = 50;
    private readonly string[] cdcTopics;
    private readonly BroadcastJobSearchService searchService;

    public BroadcastJobKafka(
        IConfiguration configuration,
        IOptions<KafkaOption> options,
        BroadcastJobSearchService searchService) : base(options)
    {
        this.searchService = searchService;
        cdcTopics = configuration
            .GetSection("Kafka:BroadcastJobCdcTopics")
            .Get<string[]>() ?? [];
    }

    protected override string TopicName => "jobs.BroadcastJobs";

    public override IEnumerable<string> GetCdcTopics() => cdcTopics;

    protected override async Task Impl_DataChangedAsync(
        string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
        CancellationToken cancellationToken)
    {
        var events = ExtractRecords(cdcItems).ToArray();
        var aggregateData = await searchService.GetAggregateDataAsync(events);
        await Task.WhenAll(aggregateData.Select(job => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, BroadcastJob>
            {
                Key = job.Key,
                Value = job.Value!
            },
            cancellationToken)));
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

        await Task.WhenAll(aggregateData.Select(job => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, BroadcastJob>
            {
                Key = job.Key,
                Value = job.Value!
            },
            cancellationToken)));

        var nextLastId = aggregateData.MinBy(job => job.Key.Id).Key.Id;
        return (nextLastId.ToString(), aggregateData.Length < BatchSize);
    }

    internal static IEnumerable<BroadcastJobCdcEvent> ExtractRecords(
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
            if (!string.Equals(
                    Convert.ToString(record["JobType"]),
                    nameof(JobType.Broadcast),
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var updates = new List<BroadcastJobUpdate>();
            if (before is not null && after is not null)
            {
                AddUpdate(updates, "JobType", before["JobType"], after["JobType"]);
                AddUpdate(updates, "Status", before["Status"], after["Status"]);
                AddUpdate(updates, "Progress", before["Progress"], after["Progress"]);
                AddUpdate(updates, "Attempts", before["Attempts"], after["Attempts"]);
                AddUpdate(updates, "ScheduledAt", before["ScheduledAt"], after["ScheduledAt"]);
                AddUpdate(updates, "StartedAt", before["StartedAt"], after["StartedAt"]);
                AddUpdate(updates, "CompletedAt", before["CompletedAt"], after["CompletedAt"]);
            }

            yield return new BroadcastJobCdcEvent
            {
                Id = Convert.ToInt64(record["Id"]),
                IsDeleted = after is null,
                Updates = updates,
                ActionType = before is null
                    ? BroadcastJobActionType.Create
                    : BroadcastJobActionType.Update
            };
        }
    }

    private static void AddUpdate(
        ICollection<BroadcastJobUpdate> updates,
        string field,
        object? before,
        object? after)
    {
        var beforeValue = Convert.ToString(
            before,
            System.Globalization.CultureInfo.InvariantCulture);
        var afterValue = Convert.ToString(
            after,
            System.Globalization.CultureInfo.InvariantCulture);
        if (beforeValue == afterValue)
            return;

        updates.Add(new BroadcastJobUpdate
        {
            Field = field,
            Before = beforeValue,
            After = afterValue
        });
    }
}
