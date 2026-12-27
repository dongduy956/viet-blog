using Notification.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Notification;

public sealed class TelegramSubscriptionProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportTelegramSubscriptionEntity> mirror)
    : KafkaSink<EntityKey, TelegramSubscription>(
        nameof(TelegramSubscriptionProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["notification.TelegramSubscriptions"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, TelegramSubscription>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportTelegramSubscriptionEntity
        {
            Id = record.Id,
            UserId = record.UserId,
            TelegramUserId = record.TelegramUserId,
            IsActive = record.IsActive,
            SubscribedAt = new DateTime(record.SubscribedAt, DateTimeKind.Utc),
            UnsubscribedAt = record.UnsubscribedAt is long unsubscribed ? new DateTime(unsubscribed, DateTimeKind.Utc) : null,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
