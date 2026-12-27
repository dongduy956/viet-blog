using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;
using Post.Infrastructure.Sinks.Avro;

namespace Tests;

[Collection("post_api")]
public sealed class post_view_search_service_test(host_post host)
{
    [Fact]
    public void maps_reporting_fields_to_enriched_payload()
    {
        var viewedAt = DateTime.UtcNow;
        var view = new PostViewEntity
        {
            Id = 11,
            PostId = 22,
            ViewedAt = viewedAt
        };

        var result = Map(view, PostViewActionType.Update);

        Assert.Equal(11, result.Id);
        Assert.Equal(22, result.PostId);
        Assert.Equal(viewedAt.Ticks, result.ViewedAt);
        Assert.Equal(PostViewActionType.Update, result.ActionType);
    }

    [Fact]
    public async Task deleted_cdc_event_emits_enriched_tombstone()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostViewSearchService>();

        var result = Assert.Single(await service.GetAggregateDataAsync(new PostViewCdcEvent
        {
            Id = 55,
            IsDeleted = true,
            ActionType = PostViewActionType.Update
        }));

        Assert.Equal(55, result.Key.Id);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task init_replay_returns_every_view_row_with_init_action()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPostViewSearchService>();
        var now = DateTime.UtcNow;
        var post = new PostEntity
        {
            AuthorId = 1,
            Title = $"View init {Guid.NewGuid():N}",
            Slug = $"view-init-{Guid.NewGuid():N}",
            Content = "content",
            Status = "published",
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Posts.Add(post);
        await db.SaveChangesAsync();

        var first = new PostViewEntity { PostId = post.Id, ViewedAt = now.AddMinutes(-1) };
        var second = new PostViewEntity { PostId = post.Id, ViewedAt = now };
        db.PostViews.AddRange(first, second);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var replay = (await service.GetAggregateDataAsync(null, 1000)).ToArray();
        var firstResult = Assert.Single(replay, item => item.Key.Id == first.Id);
        var secondResult = Assert.Single(replay, item => item.Key.Id == second.Id);

        Assert.Equal(PostViewActionType.Init, firstResult.Value!.ActionType);
        Assert.Equal(ToPostgresTicks(first.ViewedAt), firstResult.Value.ViewedAt);
        Assert.Equal(PostViewActionType.Init, secondResult.Value!.ActionType);
        Assert.Equal(ToPostgresTicks(second.ViewedAt), secondResult.Value.ViewedAt);
    }

    private static PostViewSearch Map(PostViewEntity view, PostViewActionType actionType)
    {
        var method = typeof(PostViewSearchService).GetMethod(
            "MapView",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("PostViewSearchService.MapView was not found.");

        return Assert.IsType<PostViewSearch>(method.Invoke(null, [view, actionType]));
    }

    private static long ToPostgresTicks(DateTime value) =>
        value.Ticks - value.Ticks % TimeSpan.TicksPerMicrosecond;
}
