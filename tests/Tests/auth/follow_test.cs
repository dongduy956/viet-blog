using Auth.Application.Interfaces;
using Auth.Application.Services;
using Auth.Domain.Interfaces;
using Contracts.Events;
using Auth.Domain.Entities;
using Auth.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks;
using Contracts.Protos.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class follow_test(host_auth host)
{
    [Fact]
    public async Task follow_list_and_unfollow_are_persisted_and_idempotent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var follower = (await service.CreateAsync(new UserCreation
        {
            Email = $"follower_{suffix}@example.com",
            Username = $"follower_{suffix}",
            DisplayName = "Follower",
            Password = "Password123!",
            ActorId = 1
        })).ShouldSucceed();
        var author = (await service.CreateAsync(new UserCreation
        {
            Email = $"author_{suffix}@example.com",
            Username = $"author_{suffix}",
            DisplayName = "Author",
            Password = "Password123!",
            ActorId = 1
        })).ShouldSucceed();

        Assert.True((await service.FollowAsync(
            new UserFollowTarget { UserId = author.Id }, follower.Id)).ShouldSucceed().Success);
        Assert.True((await service.FollowAsync(
            new UserFollowTarget { UserId = author.Id }, follower.Id)).ShouldSucceed().Success);
        await IndexUsersAsync(scope, author.Id);
        var followingIds = (await service.GetFollowingIdsAsync(
            new FollowingSummaryQuery(), follower.Id)).ShouldSucceed();
        Assert.Contains(author.Id, followingIds.UserIds);
        var following = (await service.ListFollowingAsync(
            new FollowingQuery(), follower.Id)).ShouldSucceed();
        Assert.Equal(1, following.TotalCount);
        Assert.Contains(following.Users, user => user.Id == author.Id);
        var followers = (await service.ListFollowersAsync(new FollowerQuery(), author.Id)).ShouldSucceed();
        Assert.Equal((1, follower.Id), (followers.TotalCount, Assert.Single(followers.Users).Id));
        Assert.Empty((await service.ListFollowersAsync(new FollowerQuery(), follower.Id)).ShouldSucceed().Users);
        Assert.Equal(401, (await service.ListFollowersAsync(new FollowerQuery(), 0)).Errors[0].StatusCode);
        (await service.FollowAsync(
            new UserFollowTarget { UserId = follower.Id }, follower.Id)).ShouldFail("Cannot follow this user");

        Assert.True((await service.UnfollowAsync(
            new UserFollowTarget { UserId = author.Id }, follower.Id)).ShouldSucceed().Success);
        Assert.True((await service.UnfollowAsync(
            new UserFollowTarget { UserId = author.Id }, follower.Id)).ShouldSucceed().Success);
        await IndexUsersAsync(scope, author.Id);
        followingIds = (await service.GetFollowingIdsAsync(
            new FollowingSummaryQuery(), follower.Id)).ShouldSucceed();
        Assert.DoesNotContain(author.Id, followingIds.UserIds);
        following = (await service.ListFollowingAsync(new FollowingQuery(), follower.Id)).ShouldSucceed();
        Assert.Empty(following.Users);
        Assert.Equal(0, following.TotalCount);
    }

    private sealed class Publisher : IReaderNotificationPublisher
    {
        public bool Fails { get; set; }
        public List<UserNotificationEvent> Sent { get; } = [];

        public Task PublishAsync(UserNotificationEvent notification, CancellationToken cancellationToken = default)
        {
            if (Fails) throw new InvalidOperationException("Offline");
            Sent.Add(notification);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task follows_retry_once_and_skip_inactive_old_and_cancelled_follows()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var now = DateTime.UtcNow;
        var users = Enumerable.Range(0, 5).Select(i => new UserEntity
        {
            Username = Guid.NewGuid().ToString("N")[..15], Email = $"{Guid.NewGuid():N}@example.com",
            DisplayName = $"Person {i}", IsActive = i != 2, CreatedAt = now, UpdatedAt = now
        }).ToArray();
        db.Users.AddRange(users);
        await db.SaveChangesAsync();
        var author = users[0].Id;
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var target = new UserFollowTarget { UserId = author };
        foreach (var user in users.Skip(1))
            (await service.FollowAsync(target, user.Id)).ShouldSucceed();
        (await service.UnfollowAsync(target, users[3].Id)).ShouldSucceed();
        db.UserFollows.Local.Single(row => row.FollowerId == users[4].Id).CreatedAt = now.AddDays(-10);
        await db.SaveChangesAsync();
        var publisher = new Publisher { Fails = true };
        var source = new FollowerNotificationService(scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>(), publisher);
        await Assert.ThrowsAsync<InvalidOperationException>(() => source.SendDueAsync());
        publisher.Fails = false;
        for (var i = 0; i < 5; i++) await source.SendDueAsync();
        var news = Assert.Single(publisher.Sent, item => item.RecipientIds.Contains(author));
        Assert.Equal((UserNotificationKinds.NewFollower, users[1].DisplayName, $"/authors/{users[1].Id}"),
            (news.Kind, news.ActorName, news.Url));
    }

    [Fact]
    public async Task following_pages_use_follow_dates_and_exclude_inactive_deleted_and_other_followers()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IUserService>();
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var now = DateTime.UtcNow.AddMinutes(-1);
        var users = Enumerable.Range(0, 9).Select(index => new UserEntity
        {
            Email = $"f{index}_{suffix}@example.com", Username = $"f{index}_{suffix}",
            DisplayName = $"Following {index}", CreatedAt = now.AddDays(index), UpdatedAt = now,
            IsActive = index != 6, DeletedAt = index == 7 ? now : null
        }).ToArray();
        database.Users.AddRange(users);
        await database.SaveChangesAsync();
        database.UserFollows.AddRange(Enumerable.Range(1, 7).Select(index => new UserFollowEntity
        {
            FollowerId = users[0].Id, FollowingId = users[index].Id,
            CreatedAt = index <= 3 ? now : now.AddMinutes(-index)
        }));
        database.UserFollows.Add(new UserFollowEntity
        {
            FollowerId = users[8].Id, FollowingId = users[0].Id, CreatedAt = now
        });
        await database.SaveChangesAsync();
        database.ChangeTracker.Clear();
        await IndexUsersAsync(scope, users.Select(user => user.Id).ToArray());

        async Task<PublicUserCatalog> Page(string after = "", string before = "") =>
            (await service.ListFollowingAsync(new FollowingQuery { Limit = 2, After = after, Before = before }, users[0].Id)).ShouldSucceed();
        var first = await Page();
        Assert.Equal(new[] { users[3].Id, users[2].Id }, first.Users.Select(user => user.Id));
        Assert.Equal(1, first.Users[0].FollowerCount);
        Assert.Empty(first.Before);
        var second = await Page(after: first.After);
        Assert.Equal(new[] { users[1].Id, users[4].Id }, second.Users.Select(user => user.Id));
        var third = await Page(after: second.After);
        Assert.Equal(users[5].Id, Assert.Single(third.Users).Id);
        Assert.Empty(third.After);
        var previous = await Page(before: third.Before);
        Assert.Equal(second.Users.Select(user => user.Id), previous.Users.Select(user => user.Id));
        var start = await Page(before: previous.Before);
        Assert.Equal(first.Users.Select(user => user.Id), start.Users.Select(user => user.Id));
        Assert.Empty(start.Before);
        Assert.All(new[] { first, second, third, previous, start }, page => Assert.Equal(5, page.TotalCount));
    }

    [Theory]
    [InlineData("invalid", "")]
    [InlineData("", "invalid")]
    [InlineData("invalid", "invalid")]
    public async Task following_rejects_invalid_cursors_without_database_access(string before, string after)
    {
        var service = new Auth.Application.Services.UserService(null!, null!, null!, null!);
        var result = await service.ListFollowingAsync(new FollowingQuery { Before = before, After = after }, 1);
        Assert.Equal("invalid_cursor", Assert.Single(result.Errors).Code);
    }

    private static async Task IndexUsersAsync(IServiceScope scope, params long[] userIds)
    {
        var searchService = scope.ServiceProvider.GetRequiredService<IUserSearchService>();
        var events = userIds.Select(userId => new UserCdcEvent { UserId = userId }).ToArray();
        await searchService.IndexToElsAsync(await searchService.GetAggregateDataAsync(events));
        await searchService.RefreshAsync();
    }
}

