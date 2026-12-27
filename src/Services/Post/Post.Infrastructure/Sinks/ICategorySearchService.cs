using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

public interface ICategorySearchService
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
    Task<ElasticsearchSearchResult> ScrollAsync(
        object? body = null,
        string? scrollId = null,
        string scroll = "1m",
        object? routing = null,
        CancellationToken cancellationToken = default);
    Task ClearScrollAsync(string scrollId, CancellationToken cancellationToken = default);
    Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, CategorySearch? Value)> data);
    Task<IEnumerable<(EntityKey Key, CategorySearch? Value)>> GetAggregateDataAsync(
        params CategoryCdcEvent[] events);
    Task<IEnumerable<(EntityKey Key, CategorySearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size);
}

public sealed class CategoryCdcEvent
{
    public long Id { get; init; }
    public bool IsDeleted { get; init; }
    public List<CategoryUpdateEvent> Updates { get; init; } = [];
    public CategoryActionType ActionType { get; init; }
}
