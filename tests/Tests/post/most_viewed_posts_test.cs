using Contracts.Protos.Post;
using Microsoft.Extensions.DependencyInjection;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;

namespace Tests;

[Collection("post_api")]
public class most_viewed_posts_test(host_post host)
{
    [Fact]
    public async Task ranks_by_views_inside_the_period_not_by_total()
    {
        var older = Published("Older favourite", totalViews: 1000, TimeSpan.FromDays(2));
        var trending = Published("Trending", totalViews: 5,
            TimeSpan.FromDays(2), TimeSpan.FromDays(2), TimeSpan.FromDays(2));

        var ranked = await RankAsync("7d", older, trending);

        Assert.Equal([trending.Id, older.Id], ranked.Select(post => post.Id));
        Assert.Equal([3L, 1L], ranked.Select(post => post.ViewCount));
        Assert.Equal(trending.Slug, ranked[0].Slug);
    }

    [Fact]
    public async Task equal_views_are_ordered_by_id()
    {
        var first = Published("First", totalViews: 1, TimeSpan.FromHours(2));
        var second = Published("Second", totalViews: 9, TimeSpan.FromHours(1));

        var ranked = await RankAsync("24h", first, second);

        Assert.Equal(new[] { first.Id, second.Id }.Order(), ranked.Select(post => post.Id));
    }

    [Fact]
    public async Task excludes_views_older_than_the_period()
    {
        var post = Published("Yesterday", totalViews: 1, TimeSpan.FromHours(25));

        Assert.Empty(await RankAsync("24h", post));
        Assert.Single(await RankAsync("7d"), item => item.Id == post.Id);
    }

    [Fact]
    public async Task hides_draft_scheduled_and_deleted_posts()
    {
        var draft = Published("Draft", totalViews: 1, TimeSpan.FromHours(1));
        draft.Status = "draft";
        var scheduled = Published("Scheduled", totalViews: 1, TimeSpan.FromHours(1));
        scheduled.PublishedAt = DateTime.UtcNow.AddDays(1);
        var deleted = Published("Deleted", totalViews: 1, TimeSpan.FromHours(1));
        deleted.DeletedAt = DateTime.UtcNow;
        var visible = Published("Visible", totalViews: 1, TimeSpan.FromHours(1));

        var ranked = await RankAsync("30d", draft, scheduled, deleted, visible);

        Assert.Equal(visible.Id, Assert.Single(ranked).Id);
    }

    [Theory]
    [InlineData("1y")]
    [InlineData("")]
    public async Task rejects_unknown_period(string period)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPublicContentService>();

        var result = await service.GetMostViewedAsync(new MostViewedPostsQuery { Period = period });

        Assert.False(result.IsSuccess);
        Assert.Equal(400, result.Errors[0].StatusCode);
    }

    private static PostEntity Published(string title, int totalViews, params TimeSpan[] viewAges)
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new PostEntity
        {
            AuthorId = 994001,
            Title = title,
            Slug = "most-viewed-" + suffix,
            Content = "Content",
            Status = "published",
            PublishedAt = DateTime.UtcNow.AddDays(-20),
            ViewCount = totalViews,
            Views = viewAges.Select(age => new PostViewEntity { ViewedAt = DateTime.UtcNow - age }).ToList()
        };
    }

    // The host database is shared, so only the posts created by the test are compared.
    private async Task<List<RankedPost>> RankAsync(string period, params PostEntity[] posts)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        db.Posts.AddRange(posts);
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IPublicContentService>();

        var result = await service.GetMostViewedAsync(new MostViewedPostsQuery { Period = period, Limit = 100 });

        Assert.True(result.IsSuccess);
        var ids = posts.Select(post => post.Id).ToHashSet();
        return result.Value!.Posts.Where(post => ids.Count == 0 || ids.Contains(post.Id)).ToList();
    }
}
