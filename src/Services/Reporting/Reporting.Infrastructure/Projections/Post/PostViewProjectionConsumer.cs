using Post.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Post;

public sealed class PostViewProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportPostViewEntity> mirror)
    : KafkaSink<EntityKey, PostViewSearch>(
        nameof(PostViewProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["post.Views"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, PostViewSearch>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportPostViewEntity
        {
            Id = record.Id,
            PostId = record.PostId,
            ViewedAt = new DateTime(record.ViewedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
