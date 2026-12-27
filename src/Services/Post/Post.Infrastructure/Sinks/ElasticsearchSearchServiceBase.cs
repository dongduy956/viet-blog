using Elasticsearch;

namespace Post.Infrastructure.Sinks;

public abstract class ElasticsearchSearchServiceBase(
    IElasticsearchClient elasticsearchClient,
    string indexName,
    object indexDefinition)
{
    protected IElasticsearchClient ElasticsearchClient { get; } = elasticsearchClient;
    protected string IndexName { get; } = indexName;

    public Task EnsureCreatedAsync(CancellationToken cancellationToken = default) =>
        ElasticsearchClient.EnsureCreatedAsync(IndexName, indexDefinition, cancellationToken);

    public Task EnsureDeletedAsync(CancellationToken cancellationToken = default) =>
        ElasticsearchClient.EnsureDeletedAsync(IndexName, cancellationToken);

    public Task DisableRefreshAsync(CancellationToken cancellationToken = default) =>
        ElasticsearchClient.SetRefreshIntervalAsync(IndexName, "-1", cancellationToken);

    public Task EnableRefreshAsync(CancellationToken cancellationToken = default) =>
        ElasticsearchClient.SetRefreshIntervalAsync(IndexName, "3s", cancellationToken);

    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        ElasticsearchClient.RefreshAsync(IndexName, cancellationToken);

    public Task<ElasticsearchSearchResult> SearchAsync(
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default) =>
        ElasticsearchClient.SearchAsync(IndexName, body, routing, cancellationToken);

    public Task<ElasticsearchSearchResult> ScrollAsync(
        object? body = null,
        string? scrollId = null,
        string scroll = "1m",
        object? routing = null,
        CancellationToken cancellationToken = default) =>
        ElasticsearchClient.ScrollAsync(
            IndexName,
            body,
            scrollId,
            scroll,
            routing,
            cancellationToken);

    public Task ClearScrollAsync(
        string scrollId,
        CancellationToken cancellationToken = default) =>
        ElasticsearchClient.ClearScrollAsync(scrollId, cancellationToken);
}
