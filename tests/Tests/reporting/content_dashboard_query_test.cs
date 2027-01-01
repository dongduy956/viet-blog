using Contracts.Protos.Post;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class content_dashboard_query_test(host_reporting host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task post_metrics_and_activity_are_calculated_from_reporting_projections()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow;

        db.Posts.AddRange(
            Post(1, "published", now.AddDays(-1), now.AddDays(-1), views: 100, saves: 7, readingMinutes: 5, featured: true),
            Post(2, "draft", now.AddDays(-2), null, views: 40, saves: 3, readingMinutes: 10),
            Post(3, "archived", now.AddDays(-20), now.AddDays(-20), views: 10, saves: 2, readingMinutes: 15));
        db.PostViews.AddRange(
            new ReportPostViewEntity { Id = 101, PostId = 1, ViewedAt = now.AddDays(-1) },
            new ReportPostViewEntity { Id = 102, PostId = 1, ViewedAt = now.AddDays(-20) });
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, ["posts:1"], days: 7, topLimit: 5);

        Assert.Equal(3, dashboard.TotalPosts);
        Assert.Equal(1, dashboard.PublishedPosts);
        Assert.Equal(1, dashboard.DraftPosts);
        Assert.Equal(1, dashboard.ArchivedPosts);
        Assert.Equal(1, dashboard.FeaturedPosts);
        Assert.Equal(2, dashboard.PostsInPeriod);
        Assert.Equal(150, dashboard.TotalViews);
        Assert.Equal(12, dashboard.TotalSaves);
        Assert.Equal(10d, dashboard.AverageReadingMinutes);
        Assert.Equal(7, dashboard.Activity.Count);
        Assert.Equal(1, dashboard.Activity.Sum(day => day.PostCount));
        Assert.Equal(1, dashboard.Activity.Sum(day => day.ViewCount));
        Assert.All(dashboard.Activity, day => Assert.Equal(0, day.CommentCount));
    }

    [Fact]
    public async Task comment_statuses_and_activity_are_calculated_independently()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow;

        db.Comments.AddRange(
            Comment(1, 1, "pending", now.AddDays(-1)),
            Comment(2, 1, "approved", now.AddDays(-1)),
            Comment(3, 1, "approved", now.AddDays(-2)),
            Comment(4, 1, "spam", now.AddDays(-20)),
            Comment(5, 1, "rejected", now.AddDays(-3)),
            Comment(6, 1, "custom", now.AddDays(-3)));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, ["comments:1"], days: 7);

        Assert.Equal(6, dashboard.TotalComments);
        Assert.Equal(1, dashboard.PendingComments);
        Assert.Equal(1, dashboard.PendingOver24Hours);
        Assert.Equal(2, dashboard.ApprovedComments);
        Assert.Equal(1, dashboard.SpamComments);
        Assert.Equal(1, dashboard.RejectedComments);
        Assert.Equal(7, dashboard.Activity.Count);
        Assert.Equal(5, dashboard.Activity.Sum(day => day.CommentCount));
        Assert.All(dashboard.Activity, day =>
        {
            Assert.Equal(0, day.PostCount);
            Assert.Equal(0, day.ViewCount);
        });
    }

    [Fact]
    public async Task top_posts_order_by_views_then_saves_then_published_time_and_include_comment_counts()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow;

        db.Posts.AddRange(
            Post(1, "published", now.AddDays(-3), now.AddDays(-3), views: 100, saves: 5),
            Post(2, "published", now.AddDays(-2), now.AddDays(-2), views: 100, saves: 8),
            Post(3, "published", now.AddDays(-1), now.AddDays(-1), views: 100, saves: 8),
            Post(4, "published", now, now, views: 90, saves: 100));
        db.Comments.AddRange(
            Comment(11, 3, "approved", now),
            Comment(12, 3, "approved", now),
            Comment(13, 2, "approved", now));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, ["posts:1", "comments:1"], days: 7, topLimit: 3);

        Assert.Equal([3L, 2L, 1L], dashboard.TopPosts.Select(post => post.Id).ToArray());
        Assert.Equal([2L, 1L, 0L], dashboard.TopPosts.Select(post => post.CommentCount).ToArray());
        var postsOnly = await GetDashboardAsync(scope.ServiceProvider, ["posts:1"]);
        Assert.All(postsOnly.TopPosts, post => Assert.Equal(0, post.CommentCount));
    }

    [Fact]
    public async Task period_rankings_use_view_dates_and_respect_author_and_category_permissions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow;
        db.Users.Add(new ReportUserEntity { Id = 1, DisplayName = "Writer" });
        db.Categories.Add(Category(5, "Science", true));
        db.Posts.AddRange(
            Post(1, "published", now.AddDays(-7), now.AddDays(-7), views: 900, categoryId: 5),
            Post(2, "published", now.AddDays(-1), now.AddDays(-1), views: 2, categoryId: 5));
        db.PostViews.AddRange(
            new ReportPostViewEntity { Id = 1, PostId = 1, ViewedAt = VietnamDay.Today.AddDays(-6) },
            new ReportPostViewEntity { Id = 2, PostId = 2, ViewedAt = now },
            new ReportPostViewEntity { Id = 3, PostId = 2, ViewedAt = now },
            new ReportPostViewEntity { Id = 4, PostId = 1, ViewedAt = now.AddDays(-7) },
            new ReportPostViewEntity { Id = 5, PostId = 1, ViewedAt = now.AddDays(-14) },
            new ReportPostViewEntity { Id = 6, PostId = 1, ViewedAt = now.AddDays(1) });
        db.Comments.Add(Comment(1, 1, "approved", now.AddDays(-8)));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, ["posts:1", "categories:1", "users:1", "comments:1"]);
        Assert.Equal([2L, 1L], dashboard.PeriodPosts.Select(item => item.Id).ToArray());
        Assert.Equal(3, Assert.Single(dashboard.PeriodAuthors).ViewCount);
        Assert.Equal("Writer", dashboard.PeriodAuthors[0].Name);
        Assert.Equal(3, Assert.Single(dashboard.PeriodCategories).ViewCount);
        Assert.Equal(1, dashboard.PreviousTotals.PostCount);
        Assert.Equal(1, dashboard.PreviousTotals.ViewCount);
        Assert.Equal(1, dashboard.PreviousTotals.CommentCount);

        var limited = await GetDashboardAsync(scope.ServiceProvider, ["posts:1"]);
        Assert.Empty(limited.PeriodAuthors);
        Assert.Empty(limited.PeriodCategories);
        Assert.Equal(0, limited.PreviousTotals.CommentCount);
        var commentsOnly = await GetDashboardAsync(scope.ServiceProvider, ["comments:1"]);
        Assert.Empty(commentsOnly.PeriodPosts);
        Assert.Equal(0, commentsOnly.PreviousTotals.ViewCount);
    }

    [Fact]
    public async Task taxonomy_totals_and_top_usage_handle_duplicates_and_invalid_json_shapes()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow;

        db.Categories.AddRange(
            Category(1, "Alpha", true),
            Category(2, "Beta", false),
            Category(3, "Gamma", true));
        db.Tags.AddRange(
            Tag(10, "Tag A", true),
            Tag(20, "Tag B", false),
            Tag(30, "Tag C", true));
        db.Series.AddRange(
            Series(100, "Series A", true),
            Series(200, "Series B", true),
            Series(300, "Series C", false));

        var post1 = Post(1, "published", now, now, categoryId: 1);
        post1.AllTagIdsJson = "[10,10,20]";
        post1.AllSeriesIdsJson = "[100,100,200]";
        var post2 = Post(2, "published", now, now, categoryId: 1);
        post2.AllTagIdsJson = "[10]";
        post2.AllSeriesIdsJson = "[200]";
        var post3 = Post(3, "published", now, now, categoryId: 2);
        post3.AllTagIdsJson = "{}";
        post3.AllSeriesIdsJson = "{}";
        db.Posts.AddRange(post1, post2, post3);
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(
            scope.ServiceProvider,
            ["posts:1", "categories:1", "tags:1", "series:1"],
            days: 7,
            topLimit: 10);

        Assert.Equal(3, dashboard.TotalCategories);
        Assert.Equal(2, dashboard.ActiveCategories);
        Assert.Equal(3, dashboard.TotalTags);
        Assert.Equal(2, dashboard.ActiveTags);
        Assert.Equal(3, dashboard.TotalSeries);
        Assert.Equal(2, dashboard.ActiveSeries);

        Assert.Equal(
            [(1L, 2L), (2L, 1L), (3L, 0L)],
            dashboard.TopCategories.Select(item => (item.Id, item.PostCount)).ToArray());
        Assert.Equal(
            [(10L, 2L), (20L, 1L), (30L, 0L)],
            dashboard.TopTags.Select(item => (item.Id, item.PostCount)).ToArray());
        Assert.Equal(
            [(200L, 2L), (100L, 1L), (300L, 0L)],
            dashboard.TopSeries.Select(item => (item.Id, item.PostCount)).ToArray());
    }

    [Fact]
    public async Task taxonomy_permissions_without_posts_return_totals_but_no_usage_rankings()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow;

        db.Categories.Add(Category(1, "Category", true));
        db.Tags.Add(Tag(10, "Tag", true));
        db.Series.Add(Series(100, "Series", true));
        var post = Post(1, "published", now, now, categoryId: 1);
        post.AllTagIdsJson = "[10]";
        post.AllSeriesIdsJson = "[100]";
        db.Posts.Add(post);
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, ["categories:1", "tags:1", "series:1"], days: 7);

        Assert.False(dashboard.CanReadPosts);
        Assert.Equal(1, dashboard.TotalCategories);
        Assert.Equal(1, dashboard.TotalTags);
        Assert.Equal(1, dashboard.TotalSeries);
        Assert.Empty(dashboard.TopCategories);
        Assert.Empty(dashboard.TopTags);
        Assert.Empty(dashboard.TopSeries);
        Assert.Equal(0, dashboard.TotalPosts);
    }

    [Theory]
    [InlineData("posts:1", true, false, false, false, false)]
    [InlineData("comments:1", false, true, false, false, false)]
    [InlineData("categories:1", false, false, true, false, false)]
    [InlineData("tags:1", false, false, false, true, false)]
    [InlineData("series:1", false, false, false, false, true)]
    public async Task permission_matrix_only_populates_authorized_sections(
        string permission,
        bool posts,
        bool comments,
        bool categories,
        bool tags,
        bool series)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow;

        db.Posts.Add(Post(1, "published", now, now, categoryId: 1));
        db.Comments.Add(Comment(2, 1, "approved", now));
        db.Categories.Add(Category(1, "Category", true));
        db.Tags.Add(Tag(10, "Tag", true));
        db.Series.Add(Series(100, "Series", true));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, [permission], days: 7);

        Assert.Equal(posts, dashboard.CanReadPosts);
        Assert.Equal(comments, dashboard.CanReadComments);
        Assert.Equal(categories, dashboard.CanReadCategories);
        Assert.Equal(tags, dashboard.CanReadTags);
        Assert.Equal(series, dashboard.CanReadSeries);
        Assert.Equal(posts ? 1 : 0, dashboard.TotalPosts);
        Assert.Equal(comments ? 1 : 0, dashboard.TotalComments);
        Assert.Equal(categories ? 1 : 0, dashboard.TotalCategories);
        Assert.Equal(tags ? 1 : 0, dashboard.TotalTags);
        Assert.Equal(series ? 1 : 0, dashboard.TotalSeries);
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(1, 7)]
    [InlineData(999, 90)]
    public async Task days_are_defaulted_and_clamped(int requestedDays, int expectedDays)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, [], days: requestedDays);

        Assert.Equal(expectedDays, dashboard.Days);
        Assert.Equal(expectedDays, dashboard.Activity.Count);
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 3)]
    [InlineData(999, 10)]
    public async Task top_limit_is_defaulted_and_clamped(int requestedTopLimit, int expectedTopLimit)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var now = DateTime.UtcNow;

        db.Posts.AddRange(Enumerable.Range(1, 12).Select(id =>
            Post(id, "published", now, now, views: 1000 - id)));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, ["posts:1"], days: 7, topLimit: requestedTopLimit);

        Assert.Equal(expectedTopLimit, dashboard.TopPosts.Count);
    }

    [Fact]
    public async Task already_cancelled_token_stops_before_querying()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var currentUser = CurrentUserTestContext.Use(
            scope.ServiceProvider,
            "posts:1",
            "comments:1",
            "categories:1",
            "tags:1",
            "series:1");
        var service = scope.ServiceProvider.GetRequiredService<IAdminContentDashboardService>();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.GetAsync(new AdminContentDashboardQuery { Days = 7, TopLimit = 5 }, cancellation.Token));
    }

    private async Task<AdminContentDashboard> GetDashboardAsync(
        IServiceProvider serviceProvider,
        string[] permissions,
        int days = 7,
        int topLimit = 5)
    {
        using var currentUser = CurrentUserTestContext.Use(serviceProvider, permissions);
        var service = serviceProvider.GetRequiredService<IAdminContentDashboardService>();
        var result = await service
            .GetAsync(new AdminContentDashboardQuery { Days = days, TopLimit = topLimit });

        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        return Assert.IsType<AdminContentDashboard>(result.Value);
    }

    private static ReportPostEntity Post(
        long id,
        string status,
        DateTime createdAt,
        DateTime? publishedAt,
        long views = 0,
        int saves = 0,
        int readingMinutes = 0,
        bool featured = false,
        long? categoryId = null) =>
        new()
        {
            Id = id,
            AuthorId = 1,
            CategoryId = categoryId,
            Title = $"Post {id}",
            Slug = $"post-{id}",
            Status = status,
            ViewCount = views,
            SaveCount = saves,
            ReadingTimeMinutes = readingMinutes,
            IsFeatured = featured,
            PublishedAt = publishedAt,
            CreatedAt = createdAt,
            EntityUpdatedAt = createdAt
        };

    private static ReportCommentEntity Comment(long id, long postId, string status, DateTime createdAt) =>
        new()
        {
            Id = id,
            PostId = postId,
            Status = status,
            CreatedAt = createdAt,
            EntityUpdatedAt = createdAt
        };

    private static ReportCategoryEntity Category(long id, string name, bool active) =>
        new() { Id = id, Name = name, IsActive = active };

    private static ReportTagEntity Tag(long id, string name, bool active) =>
        new() { Id = id, Name = name, IsActive = active };

    private static ReportSeriesEntity Series(long id, string title, bool active) =>
        new() { Id = id, Title = title, IsActive = active };
}

