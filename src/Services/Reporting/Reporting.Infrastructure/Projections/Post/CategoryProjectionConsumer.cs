using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Post;

public sealed class CategoryProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportCategoryEntity> mirror)
    : KafkaSink<EntityKey, CategorySearch>(
        nameof(CategoryProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.Categories"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, CategorySearch>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportCategoryEntity
        {
            Id = record.Id,
            Name = record.Name,
            IsActive = record.IsActive,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
