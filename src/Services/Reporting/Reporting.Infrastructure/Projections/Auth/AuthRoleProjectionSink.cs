using Auth.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Auth;

public sealed class AuthRoleProjectionSink(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportRoleEntity> mirror)
    : KafkaSink<EntityKey, Role>(
        nameof(AuthRoleProjectionSink),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["auth.Roles"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, Role>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportRoleEntity
        {
            Id = record.Id,
            Code = record.Code,
            Name = record.Name,
            IsSystem = record.IsSystem,
            IsActive = record.IsActive,
            GrantAllPermissions = record.GrantAllPermissions,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc)
        }, cancellationToken);
}
