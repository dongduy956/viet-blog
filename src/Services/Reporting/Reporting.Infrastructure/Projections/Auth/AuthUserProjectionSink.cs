using Auth.Infrastructure.Sinks.Avro;
using System.Text.Json;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.Options;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Projections.Auth;

public sealed class AuthUserProjectionSink(
    IOptions<KafkaOption> kafkaOptions,
    ReportingMirrorService<ReportUserEntity> mirror)
    : KafkaSink<EntityKey, UserSearch>(
        nameof(AuthUserProjectionSink),
        kafkaOptions.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["auth.Users"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, UserSearch>> messages,
        CancellationToken cancellationToken) =>
        mirror.ApplyAsync(messages, record => new ReportUserEntity
        {
            Id = record.Id,
            Email = record.Email,
            Username = record.Username,
            DisplayName = record.DisplayName,
            IsActive = record.IsActive,
            IsEmailConfirmed = record.IsEmailConfirmed,
            LastLoginAt = record.LastLoginAt is long lastLogin ? new DateTime(lastLogin, DateTimeKind.Utc) : null,
            CreatedAt = new DateTime(record.CreatedAt, DateTimeKind.Utc),
            EntityUpdatedAt = new DateTime(record.UpdatedAt, DateTimeKind.Utc),
            RoleIdsJson = JsonSerializer.Serialize(record.RoleIds ?? [], JsonSerializerOptions.Web),
            RoleCodesJson = JsonSerializer.Serialize(record.RoleCodes ?? [], JsonSerializerOptions.Web),
            RoleNamesJson = JsonSerializer.Serialize(record.RoleNames ?? [], JsonSerializerOptions.Web)
        }, cancellationToken);
}
