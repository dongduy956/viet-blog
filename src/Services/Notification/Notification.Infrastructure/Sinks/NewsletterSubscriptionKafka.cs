using Avro.Generic;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Notification.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Notification.Infrastructure.Sinks;

public sealed class NewsletterSubscriptionKafka
    : DbToKafkaSinkClient<EntityKey, NewsletterSubscription>
{
    private const int BatchSize = 50;
    private readonly string[] cdcTopics;
    private readonly INewsletterSubscriptionSearchService searchService;

    public NewsletterSubscriptionKafka(
        IConfiguration configuration,
        IOptions<KafkaOption> options,
        INewsletterSubscriptionSearchService searchService) : base(options)
    {
        this.searchService = searchService;
        cdcTopics = configuration
            .GetSection("Kafka:NewsletterSubscriptionCdcTopics")
            .Get<string[]>() ?? [];
    }

    protected override string TopicName => "notification.NewsletterSubscriptions";

    public override IEnumerable<string> GetCdcTopics() => cdcTopics;

    protected override async Task Impl_DataChangedAsync(
        string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
        CancellationToken cancellationToken)
    {
        var events = ExtractRecords(cdcItems).ToArray();
        var aggregateData = await searchService.GetAggregateDataAsync(events);
        await Task.WhenAll(aggregateData.Select(subscription => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, NewsletterSubscription>
            {
                Key = subscription.Key,
                Value = subscription.Value!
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

        await Task.WhenAll(aggregateData.Select(subscription => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, NewsletterSubscription>
            {
                Key = subscription.Key,
                Value = subscription.Value!
            },
            cancellationToken)));

        var nextLastId = aggregateData.MinBy(subscription => subscription.Key.Id).Key.Id;
        return (nextLastId.ToString(), aggregateData.Length < BatchSize);
    }

    internal static IEnumerable<NewsletterSubscriptionCdcEvent> ExtractRecords(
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

            var updates = new List<NewsletterSubscriptionUpdate>();
            if (before is not null && after is not null)
            {
                AddUpdate(updates, "Email", before["email"], after["email"]);
                AddUpdate(updates, "IsActive", before["is_active"], after["is_active"]);
                AddUpdate(
                    updates,
                    "SubscribedAt",
                    before["subscribed_at"],
                    after["subscribed_at"]);
                AddUpdate(
                    updates,
                    "UnsubscribedAt",
                    before["unsubscribed_at"],
                    after["unsubscribed_at"]);
            }

            yield return new NewsletterSubscriptionCdcEvent
            {
                Id = Convert.ToInt64(record["id"]),
                IsDeleted = after is null,
                Updates = updates,
                ActionType = before is null
                    ? NewsletterSubscriptionActionType.Create
                    : NewsletterSubscriptionActionType.Update
            };
        }
    }

    private static void AddUpdate(
        ICollection<NewsletterSubscriptionUpdate> updates,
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

        updates.Add(new NewsletterSubscriptionUpdate
        {
            Field = field,
            Before = beforeValue,
            After = afterValue
        });
    }
}
