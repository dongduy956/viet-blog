using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Notification.Infrastructure.Sinks.Avro;

namespace Notification.Infrastructure.Sinks;

public interface INewsletterSubscriptionSearchService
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

    Task<int> IndexToElsAsync(
        IEnumerable<(EntityKey Key, Avro.NewsletterSubscription? Value)> data);

    Task<IEnumerable<(EntityKey Key, Avro.NewsletterSubscription? Value)>>
        GetAggregateDataAsync(params NewsletterSubscriptionCdcEvent[] events);

    Task<IEnumerable<(EntityKey Key, Avro.NewsletterSubscription? Value)>>
        GetAggregateDataAsync(long? sinceId, int size);
}

public sealed class NewsletterSubscriptionCdcEvent
{
    public long Id { get; init; }
    public bool IsDeleted { get; init; }
    public List<NewsletterSubscriptionUpdate> Updates { get; init; } = [];
    public NewsletterSubscriptionActionType ActionType { get; init; }
}
