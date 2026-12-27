using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Notification.Domain.Entities;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Sinks;
using Notification.Infrastructure.Sinks.Avro;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("notification_api")]
public class telegram_subscription_search_sink_test(host_notification host)
{
    [Fact]
    public async Task aggregate_subscription_keeps_action_type_and_updates()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var service = scope.ServiceProvider
            .GetRequiredService<ITelegramSubscriptionSearchService>();
        var subscription = new TelegramSubscriptionEntity
        {
            UserId = 42,
            TelegramUserId = Random.Shared.NextInt64(1_000_000_000, long.MaxValue),
            TelegramUsername = "aggregate_reader",
            FirstName = "Aggregate",
            LastName = "Reader",
            LanguageCode = "vi",
            IsActive = false,
            SubscribedAt = DateTime.UtcNow.AddDays(-2),
            UnsubscribedAt = DateTime.UtcNow.AddDays(-1),
            CreatedAt = DateTime.UtcNow.AddDays(-2),
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        };
        db.TelegramSubscriptions.Add(subscription);
        await db.SaveChangesAsync();

        var result = (await service.GetAggregateDataAsync(
            new TelegramSubscriptionCdcEvent
            {
                Id = subscription.Id,
                ActionType = TelegramSubscriptionActionType.Update,
                Updates =
                [
                    new TelegramSubscriptionUpdate
                    {
                        Field = "IsActive",
                        Before = "True",
                        After = "False"
                    }
                ]
            })).Single();

        Assert.Equal(subscription.Id, result.Key.Id);
        Assert.NotNull(result.Value);
        Assert.Equal(TelegramSubscriptionActionType.Update, result.Value.ActionType);
        Assert.Equal(subscription.TelegramUserId, result.Value.TelegramUserId);
        var update = Assert.Single(result.Value.Updates);
        Assert.Equal("IsActive", update.Field);
    }

    [Fact]
    public async Task index_to_els_indexes_updates_and_deletes_documents()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider
            .GetRequiredService<ITelegramSubscriptionSearchService>();
        var indexedId = Random.Shared.NextInt64(1_000_000_000, long.MaxValue);
        var deletedId = indexedId - 1;

        var count = await service.IndexToElsAsync(
        [
            IndexedSubscription(indexedId),
            (new EntityKey { Id = deletedId }, null)
        ]);
        await service.RefreshAsync();
        var result = await service.SearchAsync(new
        {
            query = ElasticsearchQuery.Ids([indexedId, deletedId])
        });

        Assert.Equal(2, count);
        Assert.Equal([indexedId], result.Ids);
    }

    private static (EntityKey Key, TelegramSubscription Value) IndexedSubscription(long id) =>
        (new EntityKey { Id = id }, new TelegramSubscription
        {
            Id = id,
            UserId = 42,
            TelegramUserId = id + 100,
            TelegramUsername = "reader",
            FirstName = "Telegram",
            LastName = "Reader",
            LanguageCode = "vi",
            IsActive = true,
            SubscribedAt = DateTime.UtcNow.Ticks,
            UnsubscribedAt = null,
            CreatedAt = DateTime.UtcNow.Ticks,
            UpdatedAt = DateTime.UtcNow.Ticks,
            Updates = [],
            ActionType = TelegramSubscriptionActionType.Update
        });
}
