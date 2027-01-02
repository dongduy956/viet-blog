using Contracts.Events;
using Notification.Application.Interfaces;
using Notification.Application.Services;
using Notification.Domain.Entities;
using Notification.Domain.Interfaces;
using Notification.Infrastructure.Messaging;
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
    public async Task an_address_is_on_the_list_only_after_its_owner_confirmed()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var (service, mail) = CreateService(scope);
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var email = $"Reader.{Guid.NewGuid().ToString("N")[..12]}@Example.com";
        var stored = email.ToLowerInvariant();

        var first = (await service.SubscribeAsync(new Nc.NewsletterSubscription { Email = $"  {email}  " })).ShouldSucceed();
        // Asking again at once does not fill the mailbox.
        var again = (await service.SubscribeAsync(new Nc.NewsletterSubscription { Email = email })).ShouldSucceed();
        Assert.True(first.ConfirmationSent && again.ConfirmationSent && !again.AlreadySubscribed);
        Assert.False(await db.NewsletterSubscriptions.AnyAsync(item => item.Email == stored));
        var sent = Assert.Single(mail.Events);
        Assert.Equal(stored, sent.RecipientEmail);
        var token = ((ConfirmNewsletterMailData)sent.Data).ConfirmUrl.Split("token=")[1];

        Assert.False((await service.ConfirmAsync(new Nc.NewsletterLink { Token = token[..^2] + "xx" })).IsSuccess);
        // A link to confirm is not a link to unsubscribe.
        Assert.False((await service.UnsubscribeAsync(new Nc.NewsletterLink { Token = token })).IsSuccess);
        Assert.Equal(stored, (await service.ConfirmAsync(new Nc.NewsletterLink { Token = token })).ShouldSucceed().Email);
        var subscribedAt = (await db.NewsletterSubscriptions.SingleAsync(item => item.Email == stored && item.IsActive)).SubscribedAt;
        (await service.ConfirmAsync(new Nc.NewsletterLink { Token = token })).ShouldSucceed();

        var status = (await service.GetStatusAsync(email)).ShouldSucceed();
        Assert.True(status.IsSubscribed);
        Assert.Equal(subscribedAt, DateTime.Parse(status.SubscribedAt).ToUniversalTime(), TimeSpan.FromMilliseconds(1));
        Assert.True((await service.SubscribeAsync(new Nc.NewsletterSubscription { Email = email })).ShouldSucceed().AlreadySubscribed);
        Assert.Equal(401, (await service.GetStatusAsync(null)).Errors[0].StatusCode);
    }

    [Fact]
    public async Task unsubscribing_works_from_the_mail_and_from_the_profile()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var (service, mail) = CreateService(scope);
        var links = scope.ServiceProvider.GetRequiredService<NewsletterLinks>();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var email = $"leaving.{Guid.NewGuid():N}@example.com";
        var joined = DateTime.UtcNow.AddDays(-10);
        db.NewsletterSubscriptions.Add(CreateSubscription(email, true, joined));
        await db.SaveChangesAsync();

        var token = links.UnsubscribeUrl(email).Split("token=")[1];
        Assert.EndsWith(token, links.OneClickUnsubscribeUrl(email));
        (await service.UnsubscribeAsync(new Nc.NewsletterLink { Token = token })).ShouldSucceed();
        (await service.UnsubscribeAsync(new Nc.NewsletterLink { Token = token })).ShouldSucceed();
        var row = await db.NewsletterSubscriptions.SingleAsync(item => item.Email == email);
        Assert.False(row.IsActive);
        Assert.NotNull(row.UnsubscribedAt);

        (await service.SubscribeAsync(new Nc.NewsletterSubscription { Email = email })).ShouldSucceed();
        Assert.False(row.IsActive);
        (await service.ConfirmAsync(new Nc.NewsletterLink
        {
            Token = ((ConfirmNewsletterMailData)mail.Events.Single().Data).ConfirmUrl.Split("token=")[1]
        })).ShouldSucceed();
        Assert.True(row is { IsActive: true, UnsubscribedAt: null } && row.SubscribedAt > joined);

        Assert.Equal("email_not_confirmed", (await service.UnsubscribeOwnAsync(null)).Errors.Single().Code);
        (await service.UnsubscribeOwnAsync(email)).ShouldSucceed();
        Assert.False(row.IsActive);

        // Somebody who got a broadcast without being on the list can refuse the next one too.
        var stranger = $"stranger.{Guid.NewGuid():N}@example.com";
        (await service.UnsubscribeAsync(new Nc.NewsletterLink { Token = links.UnsubscribeUrl(stranger).Split("token=")[1] })).ShouldSucceed();
        Assert.False((await db.NewsletterSubscriptions.SingleAsync(item => item.Email == stranger)).IsActive);
    }

    [Theory]
    [InlineData("<html><body><p>Hi</p></body></html>", "</div></body></html>")]
    [InlineData("<p>Hi</p>", "</div>")]
    public void broadcasts_end_with_a_link_to_unsubscribe(string html, string end)
    {
        var mail = SmtpMailSender.WithUnsubscribeLink(html, "https://blog.test/newsletter/unsubscribe?token=a.b");
        Assert.Contains("href=\"https://blog.test/newsletter/unsubscribe?token=a.b\"", mail);
        Assert.EndsWith(end, mail);
    }

    private static (INewsletterApplicationService Service, RecordingMail Mail) CreateService(AsyncServiceScope scope)
    {
        var mail = new RecordingMail();
        return (ActivatorUtilities.CreateInstance<NewsletterApplicationService>(scope.ServiceProvider, mail), mail);
    }

    private sealed class RecordingMail : INotificationMailPublisher
    {
        public List<MailEvent> Events { get; } = [];
        public Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default)
        {
            Events.Add(mailEvent);
            return Task.CompletedTask;
        }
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
