using Auth.Infrastructure.Sinks.Avro;
using Elasticsearch;
using Kafka.Sink.Serialization.Avro;

namespace Auth.Infrastructure.Sinks;

public interface IRoleSearchService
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

    Task ClearScrollAsync(
        string scrollId,
        CancellationToken cancellationToken = default);

    Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, Avro.Role? Value)> data);

    Task<IEnumerable<(EntityKey Key, Avro.Role? Value)>> GetAggregateDataAsync(
        params RoleCdcEvent[] events);

    Task<IEnumerable<(EntityKey Key, Avro.Role? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size);
}

public sealed class RoleCdcEvent
{
    public long Id { get; init; }
    public bool IsDeleted { get; init; }
    public List<Updates> Updates { get; init; } = [];
    public ActionType ActionType { get; init; }
}