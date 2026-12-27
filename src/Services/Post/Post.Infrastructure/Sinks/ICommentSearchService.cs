using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

public interface ICommentSearchService
{
    Task<IEnumerable<(EntityKey Key, CommentSearch? Value)>> GetAggregateDataAsync(
        params CommentCdcEvent[] events);

    Task<IEnumerable<(EntityKey Key, CommentSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size);
}

public sealed class CommentCdcEvent
{
    public long Id { get; init; }
    public bool IsDeleted { get; init; }
    public CommentActionType ActionType { get; init; }
}
