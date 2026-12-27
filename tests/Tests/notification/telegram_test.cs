using Notification.Application.Interfaces;
using Notification.Application.Models;
using Notification.Domain.Entities;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nc = Contracts.Protos.Notification;

namespace Tests;

[Collection("notification_api")]
public class telegram_test(host_notification host)
{
    [Fact]
    public async Task starting_the_bot_subscribes_without_a_web_account_and_is_idempotent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITelegramApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var telegramUserId = Random.Shared.NextInt64(1_000_000_000, 9_000_000_000);

        var first = (await service.SubscribeAsync(new TelegramSubscriberRegistration(
            telegramUserId,
            "reader",
            "Telegram",
            "Reader",
            "vi"))).ShouldSucceed();
        var second = (await service.SubscribeAsync(new TelegramSubscriberRegistration(
            telegramUserId,
            "reader_updated",
            "Telegram",
            "Reader",
            "vi"))).ShouldSucceed();

        Assert.False(first.AlreadySubscribed);
        Assert.True(second.AlreadySubscribed);
        Assert.Null(second.UserId);
        var subscription = await db.TelegramSubscriptions.SingleAsync(item =>
            item.TelegramUserId == telegramUserId);
        Assert.True(subscription.IsActive);
        Assert.Equal("reader_updated", subscription.TelegramUsername);
        Assert.Null(subscription.UserId);

        (await service.UnsubscribeAsync(telegramUserId)).ShouldSucceed();
        await db.Entry(subscription).ReloadAsync();
        Assert.False(subscription.IsActive);
        Assert.NotNull(subscription.UnsubscribedAt);

        var reactivated = (await service.SubscribeAsync(new TelegramSubscriberRegistration(
            telegramUserId,
            "reader_updated",
            "Telegram",
            "Reader",
            "vi"))).ShouldSucceed();
        Assert.False(reactivated.AlreadySubscribed);
        await db.Entry(subscription).ReloadAsync();
        Assert.True(subscription.IsActive);
        Assert.Null(subscription.UnsubscribedAt);
    }

    [Fact]
    public async Task optional_connect_token_links_an_existing_bot_subscription_to_a_web_user()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITelegramApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var telegramUserId = Random.Shared.NextInt64(10_000_000_000, 19_000_000_000);
        var webUserId = Random.Shared.NextInt64(20_000, 90_000);

        (await service.SubscribeAsync(new TelegramSubscriberRegistration(
            telegramUserId,
            "linked_reader",
            "Linked",
            "Reader",
            "vi"))).ShouldSucceed();
        var challenge = (await service.GenerateConnectTokenAsync(
            new Nc.TelegramConnectTarget { UserId = webUserId },
            "@AppNotificationBot")).ShouldSucceed();
        var linked = (await service.SubscribeAsync(new TelegramSubscriberRegistration(
            telegramUserId,
            "linked_reader",
            "Linked",
            "Reader",
            "vi",
            challenge.Token))).ShouldSucceed();

        Assert.True(linked.ConnectTokenAccepted);
        Assert.False(linked.ConnectTokenInvalid);
        Assert.Equal(webUserId, linked.UserId);
        Assert.Equal(
            $"https://t.me/AppNotificationBot?start={challenge.Token}",
            challenge.ConnectUrl);
        var subscription = await db.TelegramSubscriptions.SingleAsync(item =>
            item.TelegramUserId == telegramUserId);
        Assert.Equal(webUserId, subscription.UserId);
        Assert.Single(await db.TelegramConnectTokens.Where(token =>
            token.UserId == webUserId && token.UsedAt != null).ToListAsync());
    }

    [Fact]
    public async Task admin_can_page_filter_deactivate_and_delete_telegram_subscriptions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITelegramApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var now = DateTime.UtcNow;
        var subscriptions = new[]
        {
            CreateSubscription(30_000_000_001, $"newest_{suffix}", true, now),
            CreateSubscription(30_000_000_002, $"middle_{suffix}", false, now.AddMinutes(-1)),
            CreateSubscription(30_000_000_003, $"oldest_{suffix}", true, now.AddMinutes(-2))
        };
        db.TelegramSubscriptions.AddRange(subscriptions);
        await db.SaveChangesAsync();
        var searchService = scope.ServiceProvider
            .GetRequiredService<ITelegramSubscriptionSearchService>();
        await IndexSubscriptionsAsync(
            searchService,
            subscriptions.Select(subscription => subscription.Id).ToArray());

        var firstPage = (await service.ListAsync(new Nc.SubscriberParams
        {
            Search = suffix,
            Limit = 2
        })).ShouldSucceed();
        Assert.Equal(2, firstPage.Subscribers.Count);
        Assert.Equal(subscriptions[0].TelegramUserId, firstPage.Subscribers[0].TelegramUserId);
        Assert.NotEmpty(firstPage.After);

        var secondPage = (await service.ListAsync(new Nc.SubscriberParams
        {
            Search = suffix,
            Limit = 2,
            After = firstPage.After
        })).ShouldSucceed();
        Assert.Equal(
            subscriptions[2].TelegramUserId,
            Assert.Single(secondPage.Subscribers).TelegramUserId);

        var inactive = (await service.ListAsync(new Nc.SubscriberParams
        {
            Search = suffix,
            IsActive = false,
            Limit = 10
        })).ShouldSucceed();
        Assert.Equal(
            subscriptions[1].TelegramUserId,
            Assert.Single(inactive.Subscribers).TelegramUserId);

        (await service.DeactivateAsync(new Nc.SubscriberLookup
        {
            Id = subscriptions[0].Id
        })).ShouldSucceed();
        await db.Entry(subscriptions[0]).ReloadAsync();
        Assert.False(subscriptions[0].IsActive);

        (await service.DeleteAsync(new Nc.SubscriberLookup
        {
            Id = subscriptions[0].Id
        })).ShouldSucceed();
        Assert.False(await db.TelegramSubscriptions.AnyAsync(item =>
            item.Id == subscriptions[0].Id));
    }

    [Fact]
    public async Task admin_can_delete_many_telegram_subscriptions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITelegramApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var now = DateTime.UtcNow;
        var subscriptions = new[]
        {
            CreateSubscription(Random.Shared.NextInt64(40_000_000_000, 49_000_000_000), "batch_one", true, now),
            CreateSubscription(Random.Shared.NextInt64(50_000_000_000, 59_000_000_000), "batch_two", false, now.AddMinutes(-1))
        };
        db.TelegramSubscriptions.AddRange(subscriptions);
        await db.SaveChangesAsync();

        var result = (await service.DeleteManyAsync(new Nc.SubscriptionBatchDeletion
        {
            Ids = { subscriptions[0].Id, subscriptions[1].Id, subscriptions[1].Id, long.MaxValue }
        })).ShouldSucceed();

        Assert.Equal(2, result.DeletedCount);
        Assert.False(await db.TelegramSubscriptions.AnyAsync(item =>
            item.Id == subscriptions[0].Id || item.Id == subscriptions[1].Id));
    }

    private static TelegramSubscriptionEntity CreateSubscription(
        long telegramUserId,
        string username,
        bool isActive,
        DateTime subscribedAt) => new()
    {
        TelegramUserId = telegramUserId,
        TelegramUsername = username,
        FirstName = username,
        IsActive = isActive,
        SubscribedAt = subscribedAt,
        UnsubscribedAt = isActive ? null : subscribedAt.AddMinutes(1),
        CreatedAt = subscribedAt,
        UpdatedAt = subscribedAt
    };

    private static async Task IndexSubscriptionsAsync(
        ITelegramSubscriptionSearchService searchService,
        params long[] subscriptionIds)
    {
        var aggregate = await searchService.GetAggregateDataAsync(
            subscriptionIds
                .Select(id => new TelegramSubscriptionCdcEvent { Id = id })
                .ToArray());
        await searchService.IndexToElsAsync(aggregate);
        await searchService.RefreshAsync();
    }
}
