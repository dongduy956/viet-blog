using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public class public_content_test(host_post host)
{
    private static PublicPostParams PublicPostQuery(
        string? Before = null,
        string? After = null,
        int Limit = 20,
        string? Search = null,
        long? AuthorId = null,
        string? SortBy = null) => new()
        {
            Before = Before ?? string.Empty,
            After = After ?? string.Empty,
            Limit = Limit,
            Search = Search ?? string.Empty,
            AuthorId = AuthorId ?? 0,
            SortBy = SortBy ?? string.Empty
        };

    [Fact]
    public async Task overview_only_counts_visible_content_and_reports_real_facets()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPublicContentService>();
        var suffix = Guid.NewGuid().ToString("N");
        var parentCategory = new CategoryEntity
        {
            Name = "Overview parent",
            Slug = "overview-parent-" + suffix,
            IsActive = true
        };
        var category = new CategoryEntity
        {
            Name = "Overview",
            Slug = "overview-" + suffix,
            Parent = parentCategory,
            IsActive = true
        };
        var tag = new TagEntity { Name = "Overview", Slug = "overview-" + suffix, IsActive = true };
        const long authorId = 993001;
        var published = new PostEntity
        {
            AuthorId = authorId,
            Category = category,
            Tags = [tag],
            Title = "Published",
            Slug = "published-" + suffix,
            Content = "Content",
            Status = "published",
            PublishedAt = DateTime.UtcNow.AddHours(-1),
            ReadingTimeMinutes = 4,
            ViewCount = 7
        };
        db.Posts.AddRange(published,
            new PostEntity { AuthorId = authorId, Category = category, Title = "Draft", Slug = "draft-" + suffix, Content = "Content", Status = "draft" },
            new PostEntity { AuthorId = authorId, Category = category, Title = "Scheduled", Slug = "scheduled-" + suffix, Content = "Content", Status = "published", PublishedAt = DateTime.UtcNow.AddDays(1) },
            new PostEntity { AuthorId = authorId, Category = category, Title = "Deleted", Slug = "deleted-" + suffix, Content = "Content", Status = "published", PublishedAt = DateTime.UtcNow.AddDays(-1), DeletedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var overview = (await service.GetOverviewAsync(new ContentOverviewQuery
        {
            AuthorId = authorId,
            CategorySlug = parentCategory.Slug
        })).ShouldSucceed();

        Assert.Equal(1, overview.TotalPosts);
        Assert.Equal(1, overview.TotalAuthors);
        Assert.Equal(7, overview.TotalViews);
        Assert.Equal(1, overview.Categories.Single(item => item.Id == category.Id).PostCount);
        Assert.Equal(1, overview.Categories.Single(item => item.Id == parentCategory.Id).PostCount);
        Assert.Equal(1, overview.Tags.Single(item => item.Id == tag.Id).PostCount);
        Assert.Equal(1, overview.Facets.Single(item => item.Key == "<5").PostCount);
        Assert.Equal(0, overview.Facets.Single(item => item.Key == ">10").PostCount);
    }

    [Fact]
    public async Task public_search_relevance_uses_stable_database_cursor_sort()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();
        var search = "relevance-" + Guid.NewGuid().ToString("N");
        const long authorId = 993501;
        var exact = new PostEntity
        {
            AuthorId = authorId,
            Title = search,
            Slug = search + "-exact",
            Content = "Content",
            Status = "published",
            PublishedAt = DateTime.UtcNow.AddDays(-2)
        };
        var summary = new PostEntity
        {
            AuthorId = authorId,
            Title = "Summary match",
            Slug = search + "-summary",
            Summary = search,
            Content = "Content",
            Status = "published",
            PublishedAt = DateTime.UtcNow.AddHours(-1)
        };
        db.Posts.AddRange(exact, summary);
        await db.SaveChangesAsync();

        await IndexPostsAsync(scope);
        var relevant = (await service.ListPublicAsync(
            PublicPostQuery(Search: search, AuthorId: authorId, SortBy: "relevance"), null, null)).ShouldSucceed();
        var newest = (await service.ListPublicAsync(
            PublicPostQuery(Search: search, AuthorId: authorId, SortBy: "newest"), null, null)).ShouldSucceed();

        Assert.Equal(2, relevant.TotalCount);
        Assert.Equal(summary.Id, newest.Posts[0].Id);
        Assert.Equal(newest.Posts.Select(post => post.Id), relevant.Posts.Select(post => post.Id));
    }

    [Fact]
    public async Task reader_dashboard_limits_daily_metrics_and_unfinished_posts_to_visible_personal_activity()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPublicContentService>();
        var now = DateTime.UtcNow;
        const long reader = 993202;
        PostEntity Article(string status) => new()
        {
            Status = status, Title = "Article", Slug = Guid.NewGuid().ToString("N"), AuthorId = 993201,
            Content = "Content", PublishedAt = now.AddDays(-20), ReadingTimeMinutes = 10
        };
        var started = Article("published");
        var finished = Article("published");
        var draft = Article("draft");
        db.AddRange(
            new PostViewEntity { ViewerId = reader, Post = started, ViewedAt = now, ReadingProgress = 40 },
            new PostViewEntity { ViewerId = reader, Post = started, ViewedAt = now, ReadingProgress = 10 },
            new PostViewEntity { ViewerId = reader, Post = finished, ViewedAt = now, ReadingProgress = 100 },
            new PostViewEntity { ViewerId = reader, Post = draft, ViewedAt = now, ReadingProgress = 50 },
            new SavedPostEntity { UserId = reader, Post = started, SavedAt = now.AddDays(-8) },
            new SavedPostEntity { UserId = reader, Post = finished, SavedAt = now },
            new CommentEntity { UserId = reader, Post = started, CreatedAt = now, Status = "pending" },
            new CommentEntity { UserId = reader, Post = finished, CreatedAt = now, Status = "approved" },
            new CommentEntity { UserId = reader, Post = draft, CreatedAt = now },
            new CommentEntity { UserId = reader + 1, Post = started, CreatedAt = now },
            new CommentEntity { UserId = reader, Post = started, CreatedAt = now.AddDays(-8) });
        await db.SaveChangesAsync();

        var report = (await service.GetDashboardAsync(new ReaderDashboardQuery { Days = 7 }, reader)).ShouldSucceed();
        Assert.Equal(2, report.ReadCount);
        Assert.Equal(40, Assert.Single(report.UnfinishedPosts).ReadingProgress);
        Assert.Equal(2, report.SavedCount);
        Assert.Equal(1, report.NewSavedCount);
        Assert.Single(report.Activities, item => item.Type == "save" && item.PostId == finished.Id);
        Assert.DoesNotContain(report.Activities, item => item.Type == "save" && item.PostId == started.Id);
        Assert.Equal(1, report.ApprovedComments);
        Assert.Equal(1, report.PendingComments);
        var day = Assert.Single(report.Days, day => day.PostCount > 0);
        Assert.Equal(14, day.ReadingMinutes);
        Assert.Equal(1, day.CompletedCount);
        Assert.Equal(1, day.SavedCount);
        Assert.Equal(2, day.CommentCount);
    }

    [Fact]
    public async Task reading_progress_is_scoped_to_user_monotonic_and_reflected_in_lists_and_dashboard()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPublicContentService>();
        var engagement = scope.ServiceProvider.GetRequiredService<IPostEngagementService>();
        const long readerId = 993101;
        var post = new PostEntity
        {
            AuthorId = 993102,
            Title = "Reading progress",
            Slug = "reading-" + Guid.NewGuid().ToString("N"),
            Content = "Content",
            Status = "published",
            PublishedAt = DateTime.UtcNow.AddHours(-1),
            ReadingTimeMinutes = 10
        };
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        (await engagement.RecordViewAsync(
            new PostTarget { Id = post.Id }, readerId, null, null, null)).ShouldSucceed();
        (await engagement.SaveAsync(
            new PostTarget { Id = post.Id }, readerId)).ShouldSucceed();

        (await service.RecordProgressAsync(
            new ReadingProgressUpdate { PostId = post.Id, Progress = 80 }, readerId + 1))
            .ShouldFail("Reading history not found");
        Assert.True((await service.RecordProgressAsync(
            new ReadingProgressUpdate { PostId = post.Id, Progress = 80 }, readerId)).ShouldSucceed().Success);
        Assert.True((await service.RecordProgressAsync(
            new ReadingProgressUpdate { PostId = post.Id, Progress = 20 }, readerId)).ShouldSucceed().Success);
        await IndexPostsAsync(scope);
        Assert.Equal(80, (await engagement.ListSavedAsync(
            new UserPostParams(), readerId)).ShouldSucceed().Posts.Single().ReadingProgress);
        Assert.Equal(80, (await engagement.ListHistoryAsync(
            new UserPostParams(), readerId)).ShouldSucceed().Posts.Single().ReadingProgress);
        var dashboard = (await service.GetDashboardAsync(
            new ReaderDashboardQuery { Days = 30 }, readerId)).ShouldSucceed();
        Assert.Equal(1, dashboard.ReadCount);
        Assert.Equal(8, dashboard.ReadingMinutes);
        Assert.Equal(1, dashboard.SavedCount);
        Assert.Equal(30, dashboard.Days.Count);
        Assert.Empty((await service.GetDashboardAsync(
            new ReaderDashboardQuery { Days = 30 }, readerId + 1)).ShouldSucceed().Activities);
        Assert.False((await service.RecordProgressAsync(
            new ReadingProgressUpdate { PostId = post.Id, Progress = 101 }, readerId)).IsSuccess);
        Assert.False((await service.GetDashboardAsync(
            new ReaderDashboardQuery { Days = 30 }, 0)).IsSuccess);
    }
    [Theory]
    [InlineData("newest")]
    [InlineData("oldest")]
    [InlineData("popular")]
    [InlineData("relevance")]
    public async Task public_elasticsearch_cursors_page_forward_and_backwards_with_tied_sort_values(string sortBy)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();
        var authorId = DateTime.UtcNow.Ticks;
        var publishedAt = DateTime.UtcNow.AddDays(-1);
        var search = $"cursor-{Guid.NewGuid():N}";
        var entities = Enumerable.Range(1, 5).Select(ordinal => new PostEntity
        {
            AuthorId = authorId,
            Title = $"{search} {ordinal}",
            Slug = $"cursor-{Guid.NewGuid():N}",
            Content = "Content",
            Status = "published",
            PublishedAt = publishedAt,
            ViewCount = 5
        }).ToList();
        database.Posts.AddRange(entities);
        await database.SaveChangesAsync();
        await IndexPostsAsync(scope);
        var request = PublicPostQuery(Limit: 2, Search: sortBy == "relevance" ? search : null,
            AuthorId: authorId, SortBy: sortBy);

        var first = (await service.ListPublicAsync(request, null, null)).ShouldSucceed();
        var secondRequest = request.Clone();
        secondRequest.After = first.After;
        var second = (await service.ListPublicAsync(secondRequest, null, null)).ShouldSucceed();
        var lastRequest = request.Clone();
        lastRequest.After = second.After;
        var last = (await service.ListPublicAsync(lastRequest, null, null)).ShouldSucceed();
        var previousRequest = request.Clone();
        previousRequest.Before = last.Before;
        var previous = (await service.ListPublicAsync(previousRequest, null, null)).ShouldSucceed();

        var expectedIds = sortBy == "oldest" ? entities.Select(post => post.Id).Order() : entities.Select(post => post.Id).OrderDescending();
        Assert.Equal(expectedIds, first.Posts.Concat(second.Posts).Concat(last.Posts).Select(post => post.Id));
        Assert.Equal(second.Posts.Select(post => post.Id), previous.Posts.Select(post => post.Id));
        Assert.Equal(5, last.TotalCount);
        Assert.Empty(first.Before);
        Assert.Empty(last.After);
    }

    private static async Task IndexPostsAsync(IServiceScope scope)
    {
        var searchService = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        await searchService.IndexToElsAsync(await searchService.GetAggregateDataAsync(null, int.MaxValue));
        await searchService.RefreshAsync();
    }
}
