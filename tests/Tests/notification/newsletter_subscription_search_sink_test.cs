using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Notification.Domain.Entities;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Sinks;
using Notification.Infrastructure.Sinks.Avro;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("notification_api")]
public class newsletter_subscription_search_sink_test(host_notification host)
{
    [Fact]
    public async Task aggregate_subscription_keeps_action_type_and_updates()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var service = scope.ServiceProvider
            .GetRequiredService<INewsletterSubscriptionSearchService>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var subscription = new NewsletterSubscriptionEntity
        {
            Email = $"aggregate-{suffix}@example.com",
            IsActive = false,
            SubscribedAt = DateTime.UtcNow.AddDays(-2),
            UnsubscribedAt = DateTime.UtcNow.AddDays(-1),
            CreatedAt = DateTime.UtcNow.AddDays(-2),
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        };
        db.NewsletterSubscriptions.Add(subscription);
        await db.SaveChangesAsync();

        var result = (await service.GetAggregateDataAsync(
            new NewsletterSubscriptionCdcEvent
            {
                Id = subscription.Id,
                ActionType = NewsletterSubscriptionActionType.Update,
                Updates =
                [
                    new NewsletterSubscriptionUpdate
                    {
                        Field = "IsActive",
                        Before = "True",
                        After = "False"
                    }
                ]
            })).Single();

        Assert.Equal(subscription.Id, result.Key.Id);
        Assert.NotNull(result.Value);
        Assert.Equal(
            NewsletterSubscriptionActionType.Update,
            result.Value.ActionType);
        Assert.Equal(subscription.Email, result.Value.Email);
        var update = Assert.Single(result.Value.Updates);
        Assert.Equal("IsActive", update.Field);
        Assert.Equal("True", update.Before);
        Assert.Equal("False", update.After);
    }

    [Fact]
    public async Task index_to_els_indexes_updates_and_deletes_documents()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider
            .GetRequiredService<INewsletterSubscriptionSearchService>();
        var indexedId = Random.Shared.NextInt64(1_000_000_000, long.MaxValue);
        var deletedId = indexedId - 1;
        var eventId = indexedId - 2;

        var count = await service.IndexToElsAsync(
        [
            IndexedSubscription(indexedId, "reader@example.com"),
            (new EntityKey { Id = deletedId }, null),
            (new EntityKey { Id = eventId }, new NewsletterSubscription
            {
                Id = eventId,
                Email = "event@example.com",
                IsActive = true,
                SubscribedAt = DateTime.UtcNow.Ticks,
                UnsubscribedAt = null,
                CreatedAt = DateTime.UtcNow.Ticks,
                UpdatedAt = DateTime.UtcNow.Ticks,
                Updates = [],
                ActionType = NewsletterSubscriptionActionType.Event
            })
        ]);
        await service.RefreshAsync();
        var result = await service.SearchAsync(new
        {
            query = ElasticsearchQuery.Ids([indexedId, deletedId, eventId])
        });

        Assert.Equal(2, count);
        Assert.Equal([indexedId], result.Ids);
    }

    private static (EntityKey Key, NewsletterSubscription Value) IndexedSubscription(
        long id,
        string email) =>
        (new EntityKey { Id = id }, new NewsletterSubscription
        {
            Id = id,
            Email = email,
            IsActive = true,
            SubscribedAt = DateTime.UtcNow.Ticks,
            UnsubscribedAt = null,
            CreatedAt = DateTime.UtcNow.Ticks,
            UpdatedAt = DateTime.UtcNow.Ticks,
            Updates = [],
            ActionType = NewsletterSubscriptionActionType.Update
        });
}
