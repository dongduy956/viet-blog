using Media.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Media;

public sealed class MediaFileProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportMediaFileEntity> mirror)
    : KafkaSink<EntityKey, MediaFileSearch>(
        nameof(MediaFileProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["media.Files"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, MediaFileSearch>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportMediaFileEntity
        {
            Id = record.Id,
            MimeType = record.MimeType,
            FileSize = record.FileSize,
            AltText = record.AltText,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
