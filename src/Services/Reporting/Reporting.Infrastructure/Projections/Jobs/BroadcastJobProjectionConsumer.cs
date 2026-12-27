using Jobs.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Jobs;

public sealed class BroadcastJobProjectionConsumer(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportBroadcastJobEntity> mirror)
    : KafkaSink<EntityKey, BroadcastJob>(
        nameof(BroadcastJobProjectionConsumer),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["jobs.BroadcastJobs"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, BroadcastJob>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportBroadcastJobEntity
        {
            Id = record.Id,
            RequestedBy = record.RequestedBy,
            Status = record.Status,
            Progress = record.Progress,
            Attempts = record.Attempts,
            IsScheduled = record.IsScheduled,
            ScheduledAt = record.ScheduledAt is long scheduled ? new DateTime(scheduled, DateTimeKind.Utc) : null,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc),
            StartedAt = record.StartedAt is long started ? new DateTime(started, DateTimeKind.Utc) : null,
            CompletedAt = record.CompletedAt is long completed ? new DateTime(completed, DateTimeKind.Utc) : null,
            Channel = record.Channel,
            Subject = record.Subject,
            RecipientCount = record.RecipientCount,
            Succeeded = record.Succeeded,
            Failed = record.Failed
        }, cancellationToken);
}
