using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Post;

public sealed class CommentProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportCommentEntity> mirror)
    : KafkaSink<EntityKey, CommentSearch>(
        nameof(CommentProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.Comments"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, CommentSearch>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportCommentEntity
        {
            Id = record.Id,
            PostId = record.PostId,
            Status = record.Status,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
