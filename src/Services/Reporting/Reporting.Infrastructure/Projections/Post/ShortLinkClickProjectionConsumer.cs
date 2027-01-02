using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Post;

public sealed class ShortLinkClickProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportShortLinkClickEntity> mirror)
    : KafkaSink<EntityKey, ShortLinkClick>(
        nameof(ShortLinkClickProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.ShortLinkClicks"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, ShortLinkClick>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportShortLinkClickEntity
        {
            Id = record.Id,
            LinkId = record.LinkId,
            DayStartUtc = new DateTime(record.DayStartUtc, DateTimeKind.Utc),
            Source = record.Source,
            Device = record.Device,
            Clicks = record.Clicks
        }, cancellationToken);
}
