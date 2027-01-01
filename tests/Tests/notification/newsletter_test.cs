using Notification.Application.Interfaces;
using Notification.Domain.Entities;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nc = Contracts.Protos.Notification;

namespace Tests;

[Collection("notification_api")]
public class newsletter_test(host_notification host)
{
    [Fact]
    public async Task subscribing_the_same_email_is_idempotent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<INewsletterApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var email = $"Reader.{suffix}@Example.com";

        var first = (await service.SubscribeAsync(new Nc.NewsletterSubscription
        {
            Email = $"  {email}  "
        })).ShouldSucceed();
        var second = (await service.SubscribeAsync(new Nc.NewsletterSubscription
        {
            Email = email.ToLowerInvariant()
        })).ShouldSucceed();

        Assert.False(first.AlreadySubscribed);
        Assert.True(second.AlreadySubscribed);
        Assert.Equal(first.SubscribedAt, second.SubscribedAt);

        var subscriptions = await db.NewsletterSubscriptions
            .Where(item => item.Email == email.ToLowerInvariant())
            .ToListAsync();
        var subscription = Assert.Single(subscriptions);
        Assert.True(subscription.IsActive);
        Assert.Equal(email.ToLowerInvariant(), subscription.Email);
    }

    [Fact]
    public async Task own_status_follows_the_signed_in_email()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<INewsletterApplicationService>();
        var email = $"mine.{Guid.NewGuid():N}@example.com";

        Assert.False((await service.GetStatusAsync(email)).ShouldSucceed().IsSubscribed);
        (await service.SubscribeAsync(new Nc.NewsletterSubscription { Email = email })).ShouldSucceed();
        var status = (await service.GetStatusAsync(email.ToUpperInvariant())).ShouldSucceed();

        Assert.True(status.IsSubscribed);
        Assert.NotEmpty(status.SubscribedAt);
        Assert.Equal(401, (await service.GetStatusAsync(null)).Errors[0].StatusCode);
    }

    [Fact]
    public async Task subscribing_an_inactive_email_reactivates_the_existing_row()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<INewsletterApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var email = $"inactive.{suffix}@example.com";
        var oldSubscribedAt = DateTime.UtcNow.AddDays(-10);
        var oldUpdatedAt = DateTime.UtcNow.AddDays(-5);
        var subscription = new NewsletterSubscriptionEntity
        {
            Email = email,
            IsActive = false,
            SubscribedAt = oldSubscribedAt,
            UnsubscribedAt = oldUpdatedAt,
            CreatedAt = oldSubscribedAt,
            UpdatedAt = oldUpdatedAt
        };
        db.NewsletterSubscriptions.Add(subscription);
        await db.SaveChangesAsync();

        var result = (await service.SubscribeAsync(new Nc.NewsletterSubscription
        {
            Email = $"  {email.ToUpperInvariant()}  "
        })).ShouldSucceed();
        await db.Entry(subscription).ReloadAsync();

        Assert.False(result.AlreadySubscribed);
        Assert.True(subscription.IsActive);
        Assert.Equal(email, subscription.Email);
        Assert.Null(subscription.UnsubscribedAt);
        Assert.True(subscription.SubscribedAt > oldSubscribedAt);
        Assert.True(subscription.UpdatedAt > oldUpdatedAt);
        Assert.True((DateTime.Parse(result.SubscribedAt).ToUniversalTime() - subscription.SubscribedAt).Duration()
            < TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, await db.NewsletterSubscriptions.CountAsync(item => item.Email == email));
    }

    [Fact]
    public async Task invalid_newsletter_emails_are_rejected_without_persistence()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<INewsletterApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var count = await db.NewsletterSubscriptions.CountAsync();
        var invalidEmails = new[]
        {
            "",
            "not-an-email",
            "Reader <reader@example.com>",
            new string('a', 321)
        };

        foreach (var email in invalidEmails)
        {
            (await service.SubscribeAsync(new Nc.NewsletterSubscription { Email = email }))
                .ShouldFail("A valid email address is required.");
        }

        Assert.Equal(count, await db.NewsletterSubscriptions.CountAsync());
    }

    [Fact]
    public async Task admin_can_page_filter_and_search_newsletter_subscriptions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<INewsletterApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var now = DateTime.UtcNow;
        var subscriptions = new[]
        {
            CreateSubscription($"newest-{suffix}@example.com", true, now),
            CreateSubscription($"middle-{suffix}@example.com", false, now.AddMinutes(-1)),
            CreateSubscription($"oldest-{suffix}@example.com", true, now.AddMinutes(-2))
        };
        db.NewsletterSubscriptions.AddRange(subscriptions);
        await db.SaveChangesAsync();
        var searchService = scope.ServiceProvider
            .GetRequiredService<INewsletterSubscriptionSearchService>();
        await IndexSubscriptionsAsync(
            searchService,
            subscriptions.Select(subscription => subscription.Id).ToArray());

        var firstPage = (await service.ListAsync(new Nc.SubscriberParams
        {
            Search = suffix,
            Limit = 2
        })).ShouldSucceed();

        Assert.Equal(2, firstPage.Subscribers.Count);
        Assert.Equal(subscriptions[0].Email, firstPage.Subscribers[0].Email);
        Assert.Equal(subscriptions[1].Email, firstPage.Subscribers[1].Email);
        Assert.NotEmpty(firstPage.After);

        var secondPage = (await service.ListAsync(new Nc.SubscriberParams
        {
            Search = suffix,
            Limit = 2,
            After = firstPage.After
        })).ShouldSucceed();

        Assert.Equal(subscriptions[2].Email, Assert.Single(secondPage.Subscribers).Email);
        Assert.NotEmpty(secondPage.Before);

        var previousPage = (await service.ListAsync(new Nc.SubscriberParams
        {
            Search = suffix,
            Limit = 2,
            Before = secondPage.Before
        })).ShouldSucceed();

        Assert.Equal(
            firstPage.Subscribers.Select(item => item.Email),
            previousPage.Subscribers.Select(item => item.Email));

        var inactive = (await service.ListAsync(new Nc.SubscriberParams
        {
            Search = suffix,
            Limit = 10,
            IsActive = false
        })).ShouldSucceed();

        Assert.Equal(subscriptions[1].Email, Assert.Single(inactive.Subscribers).Email);
    }

    [Fact]
    public async Task admin_can_deactivate_and_delete_newsletter_subscriptions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<INewsletterApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var subscription = CreateSubscription(
            $"manage-{suffix}@example.com",
            true,
            DateTime.UtcNow.AddDays(-1));
        db.NewsletterSubscriptions.Add(subscription);
        await db.SaveChangesAsync();

        var deactivated = (await service.DeactivateAsync(new Nc.SubscriberLookup
        {
            Id = subscription.Id
        })).ShouldSucceed();
        await db.Entry(subscription).ReloadAsync();

        Assert.True(deactivated.Success);
        Assert.False(subscription.IsActive);
        Assert.NotNull(subscription.UnsubscribedAt);

        var deleted = (await service.DeleteAsync(new Nc.SubscriberLookup
        {
            Id = subscription.Id
        })).ShouldSucceed();

        Assert.True(deleted.Success);
        Assert.False(await db.NewsletterSubscriptions.AnyAsync(item => item.Id == subscription.Id));
    }

    [Fact]
    public async Task admin_can_delete_many_newsletter_subscriptions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<INewsletterApplicationService>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var subscriptions = new[]
        {
            CreateSubscription($"batch-1-{suffix}@example.com", true, DateTime.UtcNow),
            CreateSubscription($"batch-2-{suffix}@example.com", false, DateTime.UtcNow.AddMinutes(-1))
        };
        db.NewsletterSubscriptions.AddRange(subscriptions);
        await db.SaveChangesAsync();

        var result = (await service.DeleteManyAsync(new Nc.SubscriptionBatchDeletion
        {
            Ids = { subscriptions[0].Id, subscriptions[1].Id, subscriptions[1].Id, long.MaxValue }
        })).ShouldSucceed();

        Assert.Equal(2, result.DeletedCount);
        Assert.False(await db.NewsletterSubscriptions.AnyAsync(item =>
            item.Id == subscriptions[0].Id || item.Id == subscriptions[1].Id));
    }

    private static NewsletterSubscriptionEntity CreateSubscription(
        string email,
        bool isActive,
        DateTime subscribedAt) => new()
    {
        Email = email,
        IsActive = isActive,
        SubscribedAt = subscribedAt,
        UnsubscribedAt = isActive ? null : subscribedAt.AddMinutes(1),
        CreatedAt = subscribedAt,
        UpdatedAt = subscribedAt
    };

    private static async Task IndexSubscriptionsAsync(
        INewsletterSubscriptionSearchService searchService,
        params long[] subscriptionIds)
    {
        var aggregate = await searchService.GetAggregateDataAsync(
            subscriptionIds
                .Select(id => new NewsletterSubscriptionCdcEvent { Id = id })
                .ToArray());
        await searchService.IndexToElsAsync(aggregate);
        await searchService.RefreshAsync();
    }
}
