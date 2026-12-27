using Auth.Infrastructure.Sinks.Avro;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Auth.Infrastructure.Sinks;

public sealed class RoleElsSink(IOptions<KafkaOption> options, IRoleSearchService roleService) : KafkaSink<EntityKey, Role>(nameof(RoleElsSink), options.Value, batchSize: 600)
{
    protected override IEnumerable<string> TopicNames => ["auth.Roles"];

    protected override async Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, Role>> data,
        CancellationToken cancellationToken)
    {
        await roleService.IndexToElsAsync(data.Select(item =>
            (item.Message.Key, (Role?)item.Message.Value)));
    }
}
