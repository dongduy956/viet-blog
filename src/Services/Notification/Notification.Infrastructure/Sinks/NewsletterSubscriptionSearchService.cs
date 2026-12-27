using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Notification.Infrastructure.Sinks;

public sealed class NewsletterSubscriptionSearchService(
    NotificationDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration) : INewsletterSubscriptionSearchService
{
    private static readonly object IndexDefinition = ElasticsearchIndexDefinition.Create(
        new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["email"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.EmailPrefixAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?>
                {
                    ["keyword"] = ElasticsearchFields.Keyword(ignoreAbove: 320)
                }),
            ["emailSearch"] = new Dictionary<string, object?>
            {
                ["type"] = "wildcard"
            },
            ["isActive"] = ElasticsearchFields.Boolean(),
            ["subscribedAt"] = ElasticsearchFields.Date(),
            ["unsubscribedAt"] = ElasticsearchFields.Date(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date()
        });

    private readonly string indexName =
        configuration["NewsletterSubscriptionSearch:Index"] ?? "newsletter-subscriptions";

    public Task EnsureCreatedAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.EnsureCreatedAsync(indexName, IndexDefinition, cancellationToken);

    public Task EnsureDeletedAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.EnsureDeletedAsync(indexName, cancellationToken);

    public Task DisableRefreshAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.SetRefreshIntervalAsync(indexName, "-1", cancellationToken);

    public Task EnableRefreshAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.SetRefreshIntervalAsync(indexName, "3s", cancellationToken);

    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.RefreshAsync(indexName, cancellationToken);

    public Task<ElasticsearchSearchResult> SearchAsync(
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default) =>
        elasticsearchClient.SearchAsync(indexName, body, routing, cancellationToken);

    public Task<ElasticsearchSearchResult> ScrollAsync(
        object? body = null,
        string? scrollId = null,
        string scroll = "1m",
        object? routing = null,
        CancellationToken cancellationToken = default) =>
        elasticsearchClient.ScrollAsync(
            indexName,
            body,
            scrollId,
            scroll,
            routing,
            cancellationToken);

    public Task ClearScrollAsync(
        string scrollId,
        CancellationToken cancellationToken = default) =>
        elasticsearchClient.ClearScrollAsync(scrollId, cancellationToken);

    public async Task<IEnumerable<(EntityKey Key, NewsletterSubscription? Value)>>
        GetAggregateDataAsync(long? sinceId, int size)
    {
        var events = await dbContext.NewsletterSubscriptions
            .AsNoTracking()
            .Where(subscription => sinceId == null || subscription.Id < sinceId)
            .OrderByDescending(subscription => subscription.Id)
            .Take(size)
            .Select(subscription => new NewsletterSubscriptionCdcEvent
            {
                Id = subscription.Id,
                ActionType = NewsletterSubscriptionActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, NewsletterSubscription? Value)>>
        GetAggregateDataAsync(params NewsletterSubscriptionCdcEvent[] events) =>
        await EnrichAsync(events).ToArrayAsync();

    public Task<int> IndexToElsAsync(
        IEnumerable<(EntityKey Key, NewsletterSubscription? Value)> data)
    {
        var operations = data
            .Where(item =>
                item.Value is null ||
                item.Value.ActionType != NewsletterSubscriptionActionType.Event)
            .Select(item => item.Value is null
                ? ElasticsearchBulkOperation.Delete(indexName, item.Key.Id)
                : ElasticsearchBulkOperation.IndexDocument(
                    indexName,
                    item.Value.Id,
                    new
                    {
                        id = item.Value.Id,
                        email = item.Value.Email,
                        emailSearch = item.Value.Email,
                        isActive = item.Value.IsActive,
                        subscribedAt = new DateTime(
                            item.Value.SubscribedAt,
                            DateTimeKind.Utc),
                        unsubscribedAt = item.Value.UnsubscribedAt.HasValue
                            ? new DateTime(
                                item.Value.UnsubscribedAt.Value,
                                DateTimeKind.Utc)
                            : (DateTime?)null,
                        createdAt = new DateTime(item.Value.CreatedAt, DateTimeKind.Utc),
                        updatedAt = new DateTime(item.Value.UpdatedAt, DateTimeKind.Utc)
                    }))
            .ToArray();

        return elasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, NewsletterSubscription? Value)>
        EnrichAsync(params NewsletterSubscriptionCdcEvent[] events)
    {
        if (events is null || events.Length == 0)
            yield break;

        foreach (var deleted in events.Where(item => item.IsDeleted))
            yield return (new EntityKey { Id = deleted.Id }, null);

        var activeEvents = events.Where(item => !item.IsDeleted).ToList();


        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var subscriptions = await dbContext.NewsletterSubscriptions
            .AsNoTracking()
            .Where(subscription => ids.Contains(subscription.Id))
            .ToListAsync();

        foreach (var subscription in subscriptions)
        {
            var subscriptionEvents = activeEvents
                .Where(item => item.Id == subscription.Id)
                .ToArray();
            foreach (var actionType in subscriptionEvents
                         .Select(item => item.ActionType)
                         .Distinct())
                yield return (
                        new EntityKey { Id = subscription.Id },
                        new NewsletterSubscription
                        {
                            Id = subscription.Id,
                            Email = subscription.Email,
                            IsActive = subscription.IsActive,
                            SubscribedAt = subscription.SubscribedAt.Ticks,
                            UnsubscribedAt = subscription.UnsubscribedAt?.Ticks,
                            CreatedAt = subscription.CreatedAt.Ticks,
                            UpdatedAt = subscription.UpdatedAt.Ticks,
                            Updates = [.. subscriptionEvents
                                .Where(item => item.ActionType == actionType)
                                .SelectMany(item => item.Updates)],
                            ActionType = actionType
                        });
        }
    }
}
