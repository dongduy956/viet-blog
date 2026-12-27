using Auth.Infrastructure.Sinks.Avro;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Auth.Infrastructure.Sinks;

public sealed class UserElsSink : KafkaSink<EntityKey, UserSearch>
{
    private readonly IUserSearchService userSearchService;

    public UserElsSink(IOptions<KafkaOption> options, IUserSearchService userSearchService)
        : base(nameof(UserElsSink), options.Value, batchSize: 600)
    {
        this.userSearchService = userSearchService;
    }

    protected override IEnumerable<string> TopicNames => ["auth.Users"];

    protected override Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, UserSearch>> consumeResults,
        CancellationToken cancellationToken) =>
        userSearchService.IndexToElsAsync(consumeResults.Select(item =>
            (item.Message.Key, (UserSearch?)item.Message.Value)));
}
