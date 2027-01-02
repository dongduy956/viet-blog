using Contracts.Events;
using Grpc.Net.Client;
using Contracts.Protos.Notification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Notification.Application.Services;
using Notification.Domain.Entities;
using Notification.Infrastructure.Messaging;
using Notification.Infrastructure.Persistence;

namespace Tests;

[Collection("notification_api")]
public sealed class user_notification_test(host_notification host)
{
    [Fact]
    public async Task the_bell_uses_the_signed_in_recipient_for_reads_and_unread_pages()
    {
        var (reader, other) = (NewId(), NewId());
        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new NotificationGrpcService.NotificationGrpcServiceClient(channel);
        var handler = host.GetRequiredService<UserNotificationEventHandler>();
        var item = Event($"like-{reader}", "Article", reader) with
        {
            Kind = UserNotificationKinds.CommentLike, ActorName = "", Url = "/posts/slug#comment-1"
        };
        await handler.Handle(null!, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(item));
        var filter = new MyNotificationQuery { UnreadOnly = true };
        var mine = TestAccessToken.Headers(userId: reader);
        var page = await client.ListMyNotificationsAsync(filter, mine);
        var like = Assert.Single(page.Notifications);
        Assert.Equal((item.Kind, item.Url, 1L), (like.Kind, like.Url, page.UnreadCount));
        var mark = new MyNotificationsRead { Ids = { like.Id } };
        await client.MarkMyNotificationsReadAsync(mark, TestAccessToken.Headers(userId: other));
        Assert.Single((await client.ListMyNotificationsAsync(filter, mine)).Notifications);
        Assert.Equal(0, (await client.MarkMyNotificationsReadAsync(mark, mine)).UnreadCount);
        Assert.Empty((await client.ListMyNotificationsAsync(filter, mine)).Notifications);
        Assert.True(Assert.Single((await client.ListMyNotificationsAsync(new MyNotificationQuery(), mine)).Notifications).IsRead);
    }

    [Fact]
    public async Task news_is_stored_once_per_person_and_can_be_read()
    {
        var (reader, other) = (NewId(), NewId());
        await using var scope = host.Host.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<UserNotificationEventHandler>();
        var bell = scope.ServiceProvider.GetRequiredService<UserNotificationService>();

        for (var number = 1; number <= 3; number++)
        {
            var news = Event($"post-{reader}-{number}", $"Post {number}", reader, other, reader, 0);
            await handler.StoreAsync(news);
            await handler.StoreAsync(news);
        }

        var page = (await bell.ListAsync(new MyNotificationQuery { Limit = 2 }, reader)).ShouldSucceed();
        Assert.Equal((3, true), (page.UnreadCount, page.HasMore));
        Assert.Equal(["Post 3", "Post 2"], page.Notifications.Select(item => item.Title));
        var rest = (await bell.ListAsync(
            new MyNotificationQuery { Limit = 2, BeforeId = page.Notifications[^1].Id }, reader)).ShouldSucceed();
        Assert.Equal("Post 1", Assert.Single(rest.Notifications).Title);

        Assert.Equal(2, (await bell.MarkReadAsync(
            new MyNotificationsRead { Ids = { rest.Notifications[0].Id } }, reader)).ShouldSucceed().UnreadCount);
        var unread = (await bell.ListAsync(
            new MyNotificationQuery { UnreadOnly = true, Limit = 1, BeforeId = page.Notifications[0].Id },
            reader)).ShouldSucceed();
        Assert.Equal(2, unread.UnreadCount);
        Assert.False(unread.HasMore);
        Assert.Equal(page.Notifications[1].Id, Assert.Single(unread.Notifications).Id);
        // The newest arrived after the person looked.
        Assert.Equal(1, (await bell.MarkReadAsync(
            new MyNotificationsRead { UpToId = page.Notifications[1].Id }, reader)).ShouldSucceed().UnreadCount);
        Assert.Equal(3, (await bell.ListAsync(new MyNotificationQuery(), other)).ShouldSucceed().UnreadCount);
        // Nobody reads the news of somebody else.
        await bell.MarkReadAsync(new MyNotificationsRead { Ids = { page.Notifications[0].Id } }, other);
        Assert.Equal(1, (await bell.ListAsync(new MyNotificationQuery(), reader)).ShouldSucceed().UnreadCount);
    }

    [Fact]
    public async Task forgetting_a_person_removes_the_address_only_when_it_is_theirs()
    {
        var (reader, other) = (NewId(), NewId());
        var email = $"forget-{reader}@example.com";
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var bell = scope.ServiceProvider.GetRequiredService<UserNotificationService>();
        await scope.ServiceProvider.GetRequiredService<UserNotificationEventHandler>()
            .StoreAsync(Event($"post-{reader}", "Post", reader, other));
        var now = DateTime.UtcNow;
        db.NewsletterSubscriptions.Add(new NewsletterSubscriptionEntity { Email = email, SubscribedAt = now, CreatedAt = now, UpdatedAt = now });
        db.TelegramSubscriptions.Add(new TelegramSubscriptionEntity { UserId = reader, TelegramUserId = reader, SubscribedAt = now, CreatedAt = now, UpdatedAt = now });
        await db.SaveChangesAsync();

        (await bell.ForgetAsync(reader, null)).ShouldSucceed();
        Assert.True(await db.NewsletterSubscriptions.AnyAsync(row => row.Email == email));
        (await bell.ForgetAsync(reader, email.ToUpperInvariant())).ShouldSucceed();

        Assert.False(await db.NewsletterSubscriptions.AnyAsync(row => row.Email == email));
        Assert.False(await db.TelegramSubscriptions.AnyAsync(row => row.UserId == reader));
        Assert.Equal(other, (await db.UserNotifications.SingleAsync(row => row.EventId == $"post-{reader}")).RecipientId);
    }

    private static long NewId() => Random.Shared.NextInt64(1_000_000, long.MaxValue);

    private static UserNotificationEvent Event(string id, string title, params long[] recipients) =>
        new(id, UserNotificationKinds.FollowedPost, recipients, "Author", title, "/posts/slug", DateTime.UtcNow);
}
