using Notification.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Notification;

public sealed class NewsletterSubscriptionProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportNewsletterSubscriptionEntity> mirror)
    : KafkaSink<EntityKey, NewsletterSubscription>(
        nameof(NewsletterSubscriptionProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["notification.NewsletterSubscriptions"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, NewsletterSubscription>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportNewsletterSubscriptionEntity
        {
            Id = record.Id,
            Email = record.Email,
            IsActive = record.IsActive,
            SubscribedAt = new DateTime(record.SubscribedAt, DateTimeKind.Utc),
            UnsubscribedAt = record.UnsubscribedAt is long unsubscribed ? new DateTime(unsubscribed, DateTimeKind.Utc) : null,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
