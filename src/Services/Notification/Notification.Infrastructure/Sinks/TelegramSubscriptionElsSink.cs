using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Notification.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Notification.Infrastructure.Sinks;

public sealed class TelegramSubscriptionElsSink(
    IOptions<KafkaOption> options,
    ITelegramSubscriptionSearchService searchService)
    : KafkaSink<EntityKey, TelegramSubscription>(
        nameof(TelegramSubscriptionElsSink),
        options.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames =>
        ["notification.TelegramSubscriptions"];

    protected override async Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, TelegramSubscription>> data,
        CancellationToken cancellationToken)
    {
        await searchService.IndexToElsAsync(data.Select(item =>
            (item.Message.Key, (TelegramSubscription?)item.Message.Value)));
    }
}
