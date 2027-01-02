using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

public interface IShortLinkSearchService
{
    Task EnsureCreatedAsync(CancellationToken cancellationToken = default);
    Task EnsureDeletedAsync(CancellationToken cancellationToken = default);
    Task DisableRefreshAsync(CancellationToken cancellationToken = default);
    Task EnableRefreshAsync(CancellationToken cancellationToken = default);
    Task RefreshAsync(CancellationToken cancellationToken = default);
    Task<ElasticsearchSearchResult> SearchAsync(
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default);
    Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, ShortLinkSearch? Value)> data);
    Task<IEnumerable<(EntityKey Key, ShortLinkSearch? Value)>> GetAggregateDataAsync(
        params ShortLinkCdcEvent[] events);
    Task<IEnumerable<(EntityKey Key, ShortLinkSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size);
}

/// <summary>A change of a link, or of the post or author that links lead to. One of the ids is set.</summary>
public sealed class ShortLinkCdcEvent
{
    public long? LinkId { get; init; }
    public long? PostId { get; init; }
    public long? AuthorId { get; init; }
    public ShortLinkActionType ActionType { get; init; } = ShortLinkActionType.Update;
}
