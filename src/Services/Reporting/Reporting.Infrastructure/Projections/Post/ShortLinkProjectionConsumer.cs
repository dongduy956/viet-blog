using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Post;

public sealed class ShortLinkProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportShortLinkEntity> mirror)
    : KafkaSink<EntityKey, ShortLinkSearch>(
        nameof(ShortLinkProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.ShortLinks"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, ShortLinkSearch>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportShortLinkEntity
        {
            Id = record.Id,
            Code = record.Code,
            TargetType = record.TargetType,
            IsShared = record.IsShared,
            HasPassword = record.HasPassword,
            IsActive = record.IsActive,
            ExpiresAt = record.ExpiresAt is long expiry ? new DateTime(expiry, DateTimeKind.Utc) : null,
            UtmCampaign = record.UtmCampaign ?? string.Empty,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
