namespace Elasticsearch;

public interface IElasticsearchClient
{
    Task EnsureCreatedAsync(
        string indexName,
        object definition,
        CancellationToken cancellationToken = default);

    Task EnsureDeletedAsync(string indexName, CancellationToken cancellationToken = default);

    Task SetRefreshIntervalAsync(
        string indexName,
        string refreshInterval,
        CancellationToken cancellationToken = default);

    Task RefreshAsync(string indexName, CancellationToken cancellationToken = default);

    Task<int> BulkAsync(
        IEnumerable<ElasticsearchBulkOperation> operations,
        CancellationToken cancellationToken = default);

    Task<ElasticsearchSearchResult> SearchAsync(
        string indexName,
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default);

    Task<ElasticsearchSearchResult> ScrollAsync(
        string indexName,
        object? body = null,
        string? scrollId = null,
        string scroll = "1m",
        object? routing = null,
        CancellationToken cancellationToken = default);

    Task ClearScrollAsync(
        string scrollId,
        CancellationToken cancellationToken = default);
}
