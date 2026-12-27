using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

public interface IPostViewSearchService
{
    Task<IEnumerable<(EntityKey Key, PostViewSearch? Value)>> GetAggregateDataAsync(
        params PostViewCdcEvent[] events);

    Task<IEnumerable<(EntityKey Key, PostViewSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size);
}

public sealed class PostViewCdcEvent
{
    public long Id { get; init; }
    public bool IsDeleted { get; init; }
    public PostViewActionType ActionType { get; init; }
}
