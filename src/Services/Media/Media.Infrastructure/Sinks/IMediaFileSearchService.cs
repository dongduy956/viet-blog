using Kafka.Sink.Serialization.Avro;
using Media.Infrastructure.Sinks.Avro;

namespace Media.Infrastructure.Sinks;

public interface IMediaFileSearchService
{
    Task<IEnumerable<(EntityKey Key, MediaFileSearch? Value)>> GetAggregateDataAsync(
        params MediaFileCdcEvent[] events);

    Task<IEnumerable<(EntityKey Key, MediaFileSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size);
}

public sealed class MediaFileCdcEvent
{
    public long Id { get; init; }
    public bool IsDeleted { get; init; }
    public MediaFileActionType ActionType { get; init; }
}
