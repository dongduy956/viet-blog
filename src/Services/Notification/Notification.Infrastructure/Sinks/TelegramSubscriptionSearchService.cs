using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Notification.Infrastructure.Sinks;

public sealed class TelegramSubscriptionSearchService(
    NotificationDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration) : ITelegramSubscriptionSearchService
{
    private static readonly object IndexDefinition = ElasticsearchIndexDefinition.Create(
        new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["userId"] = ElasticsearchFields.Long(),
            ["telegramUserId"] = ElasticsearchFields.Long(),
            ["telegramUsername"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixShortAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer),
            ["telegramUsernameSearch"] = WildcardField(),
            ["firstName"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer),
            ["firstNameSearch"] = WildcardField(),
            ["lastName"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer),
            ["lastNameSearch"] = WildcardField(),
            ["languageCode"] = ElasticsearchFields.Keyword(ignoreAbove: 20),
            ["isActive"] = ElasticsearchFields.Boolean(),
            ["subscribedAt"] = ElasticsearchFields.Date(),
            ["unsubscribedAt"] = ElasticsearchFields.Date(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date()
        });

    private readonly string indexName =
        configuration["TelegramSubscriptionSearch:Index"] ?? "telegram-subscriptions";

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

    public async Task<IEnumerable<(EntityKey Key, TelegramSubscription? Value)>>
        GetAggregateDataAsync(long? sinceId, int size)
    {
        var events = await dbContext.TelegramSubscriptions
            .AsNoTracking()
            .Where(subscription => sinceId == null || subscription.Id < sinceId)
            .OrderByDescending(subscription => subscription.Id)
            .Take(size)
            .Select(subscription => new TelegramSubscriptionCdcEvent
            {
                Id = subscription.Id,
                ActionType = TelegramSubscriptionActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, TelegramSubscription? Value)>>
        GetAggregateDataAsync(params TelegramSubscriptionCdcEvent[] events) =>
        await EnrichAsync(events).ToArrayAsync();

    public Task<int> IndexToElsAsync(
        IEnumerable<(EntityKey Key, TelegramSubscription? Value)> data)
    {
        var operations = data
            .Where(item =>
                item.Value is null ||
                item.Value.ActionType != TelegramSubscriptionActionType.Event)
            .Select(item => item.Value is null
                ? ElasticsearchBulkOperation.Delete(indexName, item.Key.Id)
                : ElasticsearchBulkOperation.IndexDocument(
                    indexName,
                    item.Value.Id,
                    new
                    {
                        id = item.Value.Id,
                        userId = item.Value.UserId,
                        telegramUserId = item.Value.TelegramUserId,
                        telegramUsername = item.Value.TelegramUsername,
                        telegramUsernameSearch = item.Value.TelegramUsername,
                        firstName = item.Value.FirstName,
                        firstNameSearch = item.Value.FirstName,
                        lastName = item.Value.LastName,
                        lastNameSearch = item.Value.LastName,
                        languageCode = item.Value.LanguageCode,
                        isActive = item.Value.IsActive,
                        subscribedAt = Utc(item.Value.SubscribedAt),
                        unsubscribedAt = item.Value.UnsubscribedAt.HasValue
                            ? Utc(item.Value.UnsubscribedAt.Value)
                            : (DateTime?)null,
                        createdAt = Utc(item.Value.CreatedAt),
                        updatedAt = Utc(item.Value.UpdatedAt)
                    }))
            .ToArray();

        return elasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, TelegramSubscription? Value)>
        EnrichAsync(params TelegramSubscriptionCdcEvent[] events)
    {
        if (events is null || events.Length == 0)
            yield break;

        foreach (var deleted in events.Where(item => item.IsDeleted))
            yield return (new EntityKey { Id = deleted.Id }, null);

        var activeEvents = events.Where(item => !item.IsDeleted).ToList();
        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var subscriptions = await dbContext.TelegramSubscriptions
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
                        new TelegramSubscription
                        {
                            Id = subscription.Id,
                            UserId = subscription.UserId,
                            TelegramUserId = subscription.TelegramUserId,
                            TelegramUsername = subscription.TelegramUsername,
                            FirstName = subscription.FirstName,
                            LastName = subscription.LastName,
                            LanguageCode = subscription.LanguageCode,
                            IsActive = subscription.IsActive,
                            SubscribedAt = subscription.SubscribedAt.Ticks,
                            UnsubscribedAt = subscription.UnsubscribedAt?.Ticks,
                            CreatedAt = subscription.CreatedAt.Ticks,
                            UpdatedAt = subscription.UpdatedAt.Ticks,
                            Updates = subscriptionEvents
                                .Where(item => item.ActionType == actionType)
                                .SelectMany(item => item.Updates)
                                .ToList(),
                            ActionType = actionType
                        });
        }
    }

    private static Dictionary<string, object?> WildcardField() => new()
    {
        ["type"] = "wildcard"
    };

    private static DateTime Utc(long ticks) => new(ticks, DateTimeKind.Utc);
}
