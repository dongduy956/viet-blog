using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Post;

public sealed class SeriesProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportSeriesEntity> mirror)
    : KafkaSink<EntityKey, SeriesSearch>(
        nameof(SeriesProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.Series"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, SeriesSearch>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportSeriesEntity
        {
            Id = record.Id,
            Title = record.Title,
            IsActive = record.IsActive,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
