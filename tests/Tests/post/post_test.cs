using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;
using Google.Protobuf.WellKnownTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public class post_test(host_post host)
{
    private static string ShortUid() => Guid.NewGuid().ToString("N")[..8];
    private static string UniqueSlug() => $"post_{ShortUid()}";

    private static PostCreation CreatePost(
        long authorId,
        long? categoryId,
        string title,
        string slug,
        string? summary,
        string content,
        string? contentType,
        List<long> tagIds,
        bool isFeatured,
        List<long>? seriesIds = null)
    {
        var request = new PostCreation
        {
            AuthorId = authorId,
            CategoryId = categoryId ?? 0,
            Title = title,
            Slug = slug,
            Summary = summary ?? string.Empty,
            Content = content,
            ContentType = contentType ?? string.Empty,
            IsFeatured = isFeatured
        };
        request.TagIds.AddRange(tagIds);
        if (seriesIds != null) request.SeriesIds.AddRange(seriesIds);
        return request;
    }

    private static PostUpdate UpdatePost(
        long id,
        long? categoryId,
        string? title,
        string? slug,
        string? summary,
        string? content,
        string? status,
        List<long>? tagIds,
        bool? isFeatured,
        List<long>? seriesIds = null)
    {
        var request = new PostUpdate
        {
            Id = id,
            CategoryId = categoryId ?? 0,
            Title = title ?? string.Empty,
            Slug = slug ?? string.Empty,
            Summary = summary ?? string.Empty,
            Content = content ?? string.Empty,
            Status = status ?? string.Empty,
            IsFeatured = isFeatured ?? false
        };
        if (tagIds != null) request.TagIds.AddRange(tagIds);
        if (seriesIds != null) request.SeriesIds.AddRange(seriesIds);
        return request;
    }

    private static PostParams SearchPost(
        string? Before,
        string? After,
        int Limit = 20,
        string? Search = null,
        List<long>? AuthorIds = null,
        List<long>? CategoryIds = null,
        List<string>? Statuses = null,
        bool? IsFeatured = null,
        List<long>? TagIds = null,
        List<long>? SeriesIds = null,
        DateTime? CreatedAtFrom = null,
        DateTime? CreatedAtTo = null,
        DateTime? PublishedAtFrom = null,
        DateTime? PublishedAtTo = null)
    {
        var request = new PostParams
        {
            Before = Before ?? string.Empty,
            After = After ?? string.Empty,
            Limit = Limit,
            Search = Search ?? string.Empty
        };
        if (AuthorIds != null) request.AuthorIds.AddRange(AuthorIds);
        if (CategoryIds != null) request.CategoryIds.AddRange(CategoryIds);
        if (Statuses != null) request.Statuses.AddRange(Statuses);
        if (IsFeatured.HasValue) request.IsFeatured = IsFeatured.Value;
        if (TagIds != null) request.TagIds.AddRange(TagIds);
        if (SeriesIds != null) request.SeriesIds.AddRange(SeriesIds);
        if (CreatedAtFrom.HasValue) request.CreatedAtFrom = Timestamp.FromDateTime(CreatedAtFrom.Value.ToUniversalTime());
        if (CreatedAtTo.HasValue) request.CreatedAtTo = Timestamp.FromDateTime(CreatedAtTo.Value.ToUniversalTime());
        if (PublishedAtFrom.HasValue) request.PublishedAtFrom = Timestamp.FromDateTime(PublishedAtFrom.Value.ToUniversalTime());
        if (PublishedAtTo.HasValue) request.PublishedAtTo = Timestamp.FromDateTime(PublishedAtTo.Value.ToUniversalTime());
        return request;
    }

    private static PublicPostParams PublicPostQuery(string? Search = null) => new()
    {
        Search = Search ?? string.Empty,
        Limit = 20
    };

    private static CategoryCreation CreateCategory(
        string name,
        string slug,
        string? description,
        long? parentId) => new()
        {
            Name = name,
            Slug = slug,
            Description = description ?? string.Empty,
            ParentId = parentId ?? 0
        };

    private static TagCreation CreateTag(string name, string slug, string? description) => new()
    {
        Name = name,
        Slug = slug,
        Description = description ?? string.Empty
    };

    private static SeriesCreation CreateSeries(
        string title,
        string slug,
        string? description,
        long? coverMediaId) => new()
        {
            Title = title,
            Slug = slug,
            Description = description ?? string.Empty,
            CoverMediaId = coverMediaId ?? 0
        };

    private static CommentCreation CreateComment(
        long postId,
        long userId,
        string content,
        long? parentId) => new()
        {
            PostId = postId,
            UserId = userId,
            Content = content,
            ParentId = parentId ?? 0
        };

    private static CommentParams SearchComment(long postId) => new() { PostId = postId };

    private static BatchDeletion DeleteManyRequest(IEnumerable<long> ids)
    {
        var request = new BatchDeletion();
        request.Ids.AddRange(ids);
        return request;
    }

    [Fact]
    public async Task create_post_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var slug = UniqueSlug();
        var result = (await service.CreateAsync(
            CreatePost(1, null, "Test PostEntity", slug, "Summary", "Content", "markdown", [], false))).ShouldSucceed().Post;

        Assert.NotNull(result);
        Assert.NotEqual(0L, result.Id);
        Assert.Equal("Test PostEntity", result.Title);
        Assert.Equal(slug, result.Slug);
        Assert.Equal("draft", result.Status);
    }

    [Fact]
    public async Task get_post_by_id_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var created = (await service.CreateAsync(
            CreatePost(1, null, "Get Test", UniqueSlug(), null, "Content", null, [], false))).ShouldSucceed().Post;

        var result = (await service.GetByIdAsync(
            new PostLookup { Id = created.Id })).ShouldSucceed().Post;

        Assert.NotNull(result);
        Assert.Equal(created.Id, result.Id);
        Assert.Equal(created.Title, result.Title);
    }

    [Fact]
    public async Task get_post_not_found()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var result = await service.GetByIdAsync(new PostLookup { Id = 999999L });
        result.ShouldFail("Post not found");
    }

    [Fact]
    public async Task update_post_title_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var created = (await service.CreateAsync(
            CreatePost(1, null, "Original", UniqueSlug(), null, "Content", null, [], false))).ShouldSucceed().Post;

        var updated = (await service.UpdateAsync(
            UpdatePost(created.Id, null, "Updated Title", null, null, null, null, null, null))).ShouldSucceed().Post;

        Assert.Equal("Updated Title", updated.Title);
    }

    [Fact]
    public async Task update_post_not_found_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var result = await service.UpdateAsync(
            UpdatePost(999999L, null, "Title", null, null, null, null, null, null));
        result.ShouldFail("Post not found");
    }

    [Fact]
    public async Task delete_post_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var created = (await service.CreateAsync(
            CreatePost(1, null, "To Delete", UniqueSlug(), null, "Content", null, [], false))).ShouldSucceed().Post;

        var deleted = (await service.DeleteAsync(
            new PostLookup { Id = created.Id })).ShouldSucceed();
        Assert.True(deleted.Success);

        var result = await service.GetByIdAsync(new PostLookup { Id = created.Id });
        result.ShouldFail("Post not found");
    }

    [Fact]
    public async Task delete_not_found_returns_false()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var result = await service.DeleteAsync(new PostLookup { Id = 999999L });
        result.ShouldFail("Post not found");
    }

    [Fact]
    public async Task delete_many_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var p1 = (await service.CreateAsync(
            CreatePost(1, null, "DM1", UniqueSlug(), null, "C", null, [], false))).ShouldSucceed().Post;
        var p2 = (await service.CreateAsync(
            CreatePost(1, null, "DM2", UniqueSlug(), null, "C", null, [], false))).ShouldSucceed().Post;

        var ids = new List<long> { p1.Id, p2.Id };
        var deleted = (await service.DeleteManyAsync(DeleteManyRequest(ids))).ShouldSucceed();

        Assert.Equal(2, deleted.DeletedCount);

        foreach (var id in ids)
        {
            var result = await service.GetByIdAsync(new PostLookup { Id = id });
            result.ShouldFail("Post not found");
        }
    }

    [Fact]
    public async Task delete_many_not_found_returns_zero()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var result = (await service.DeleteManyAsync(
            DeleteManyRequest([999991L, 999992L]))).ShouldSucceed();
        Assert.Equal(0, result.DeletedCount);
    }

    [Fact]
    public async Task list_posts_paginates_forward()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var p1 = (await service.CreateAsync(
            CreatePost(1, null, "LF1", UniqueSlug(), null, "C", null, [], false))).ShouldSucceed().Post;
        var p2 = (await service.CreateAsync(
            CreatePost(1, null, "LF2", UniqueSlug(), null, "C", null, [], false))).ShouldSucceed().Post;
        var p3 = (await service.CreateAsync(
            CreatePost(1, null, "LF3", UniqueSlug(), null, "C", null, [], false))).ShouldSucceed().Post;
        await IndexPostsAsync(scope);

        var page1 = (await service.ListAsync(SearchPost(null, null, 2))).ShouldSucceed();
        Assert.NotNull(page1);
        Assert.Equal(2, page1.Posts.Count);
        Assert.Equal(p3.Id, page1.Posts[0].Id);
        Assert.Equal(p2.Id, page1.Posts[1].Id);
        Assert.NotNull(page1.After);
        Assert.Empty(page1.Before);

        var page2 = (await service.ListAsync(SearchPost(null, page1.After, 2))).ShouldSucceed();
        Assert.NotNull(page2);
        Assert.NotEmpty(page2.Posts);
        Assert.Equal(p1.Id, page2.Posts[0].Id);
        Assert.NotNull(page2.Before);

        var backToPage1 = (await service.ListAsync(
            SearchPost(page2.Before, null, 2))).ShouldSucceed();
        Assert.NotNull(backToPage1);
        Assert.Equal(2, backToPage1.Posts.Count);
        Assert.Equal(p3.Id, backToPage1.Posts[0].Id);
        Assert.Equal(p2.Id, backToPage1.Posts[1].Id);
        Assert.NotNull(backToPage1.After);
    }

    [Fact]
    public async Task list_posts_returns_ordered_by_created_at_desc()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();

        var p1 = (await service.CreateAsync(
            CreatePost(1, null, "OR1", UniqueSlug(), null, "C", null, [], false))).ShouldSucceed().Post;
        var p2 = (await service.CreateAsync(
            CreatePost(1, null, "OR2", UniqueSlug(), null, "C", null, [], false))).ShouldSucceed().Post;
        await IndexPostsAsync(scope);

        var result = (await service.ListAsync(SearchPost(null, null, 10))).ShouldSucceed();
        Assert.NotEmpty(result.Posts);

        var ids = result.Posts.Select(p => p.Id).ToList();
        var idx1 = ids.IndexOf(p1.Id);
        var idx2 = ids.IndexOf(p2.Id);
        Assert.True(idx2 >= 0 && idx1 >= 0);
        Assert.True(idx2 < idx1, "p2 (created later) should appear before p1");
    }

    [Fact]
    public async Task list_posts_returns_category_tags_and_series_details()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var postService = scope.ServiceProvider.GetRequiredService<IPostService>();
        var categoryService = scope.ServiceProvider.GetRequiredService<ICategoryService>();
        var tagService = scope.ServiceProvider.GetRequiredService<ITagService>();
        var seriesService = scope.ServiceProvider.GetRequiredService<ISeriesService>();
        var dbContext = scope.ServiceProvider.GetRequiredService<PostDbContext>();

        var category = (await categoryService.CreateAsync(
            CreateCategory("List category", $"cat_{ShortUid()}", "CategoryEntity description", null)))
            .ShouldSucceed().Category;
        var tag = (await tagService.CreateAsync(
            CreateTag("List tag", $"tag_{ShortUid()}", "TagEntity description")))
            .ShouldSucceed().Tag;
        var series = (await seriesService.CreateAsync(
            CreateSeries("List series", $"series_{ShortUid()}", "SeriesEntity description", null)))
            .ShouldSucceed().Series;
        var created = (await postService.CreateAsync(
            CreatePost(1, category.Id, "Relations", UniqueSlug(), null, "C", null, [tag.Id], false)))
            .ShouldSucceed().Post;

        var postEntity = await dbContext.Posts
            .Include(post => post.Series)
            .SingleAsync(post => post.Id == created.Id);
        var seriesEntity = await dbContext.Series.SingleAsync(item => item.Id == series.Id);
        postEntity.Series.Add(seriesEntity);
        await dbContext.SaveChangesAsync();

        var result = (await postService.ListAsync(SearchPost(null, null, 100))).ShouldSucceed();
        var post = Assert.Single(result.Posts, item => item.Id == created.Id);

        Assert.Equal(category.Id, post.Category?.Id);
        Assert.Equal(category.Name, post.Category?.Name);
        Assert.Contains(post.Tags, item => item.Id == tag.Id && item.Name == tag.Name);
        Assert.Contains(post.Series, item => item.Id == series.Id && item.Title == series.Title);
    }

    [Fact]
    public async Task list_posts_filters_by_search_author_status_featured_and_created_at()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();
        var search = $"PostEntity Filter {Guid.NewGuid():N}";

        var older = (await service.CreateAsync(
            CreatePost(1, null, $"{search} Older", UniqueSlug(), null, "C", null, [], true)))
            .ShouldSucceed().Post;
        await Task.Delay(10);
        var newer = (await service.CreateAsync(
            CreatePost(1, null, $"{search} Newer", UniqueSlug(), null, "C", null, [], true)))
            .ShouldSucceed().Post;
        await IndexPostsAsync(scope);

        var result = (await service.ListAsync(SearchPost(
            null,
            null,
            10,
            search,
            AuthorIds: [1],
            Statuses: ["draft"],
            IsFeatured: true,
            CreatedAtFrom: DateTime.Parse(newer.CreatedAt).ToUniversalTime()))).ShouldSucceed();

        var post = Assert.Single(result.Posts);
        Assert.Equal(newer.Id, post.Id);
        Assert.NotEqual(older.Id, post.Id);
    }

    [Fact]
    public async Task create_post_with_series_ids_assigns_series_successfully()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var postService = scope.ServiceProvider.GetRequiredService<IPostService>();
        var seriesService = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var series1 = (await seriesService.CreateAsync(
            CreateSeries("Series 1", $"series_{ShortUid()}", "Desc 1", null))).ShouldSucceed().Series;
        var series2 = (await seriesService.CreateAsync(
            CreateSeries("Series 2", $"series_{ShortUid()}", "Desc 2", null))).ShouldSucceed().Series;

        var created = (await postService.CreateAsync(
            CreatePost(1, null, "Post with series", UniqueSlug(), "Summary", "Content", null, [], false, [series1.Id, series2.Id])))
            .ShouldSucceed().Post;

        Assert.NotNull(created);
        Assert.Equal(2, created.Series.Count);
        Assert.Contains(created.Series, s => s.Id == series1.Id && s.Title == "Series 1");
        Assert.Contains(created.Series, s => s.Id == series2.Id && s.Title == "Series 2");

        var fetched = (await postService.GetByIdAsync(
            new PostLookup { Id = created.Id })).ShouldSucceed().Post;
        Assert.NotNull(fetched);
        Assert.Equal(2, fetched.Series.Count);
        Assert.Contains(fetched.Series, s => s.Id == series1.Id);
        Assert.Contains(fetched.Series, s => s.Id == series2.Id);
    }

    [Fact]
    public async Task update_post_with_series_ids_updates_series_successfully()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var postService = scope.ServiceProvider.GetRequiredService<IPostService>();
        var seriesService = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var s1 = (await seriesService.CreateAsync(
            CreateSeries("S1", $"series_{ShortUid()}", null, null))).ShouldSucceed().Series;
        var s2 = (await seriesService.CreateAsync(
            CreateSeries("S2", $"series_{ShortUid()}", null, null))).ShouldSucceed().Series;
        var s3 = (await seriesService.CreateAsync(
            CreateSeries("S3", $"series_{ShortUid()}", null, null))).ShouldSucceed().Series;

        // Create with S1
        var post = (await postService.CreateAsync(
            CreatePost(1, null, "To Update Series", UniqueSlug(), null, "Content", null, [], false, [s1.Id])))
            .ShouldSucceed().Post;
        Assert.Single(post.Series, s => s.Id == s1.Id);

        // Update to S2 and S3 (S1 should be removed)
        var updated = (await postService.UpdateAsync(
            UpdatePost(post.Id, null, null, null, null, null, null, null, null, [s2.Id, s3.Id])))
            .ShouldSucceed().Post;
        Assert.Equal(2, updated.Series.Count);
        Assert.Contains(updated.Series, s => s.Id == s2.Id);
        Assert.Contains(updated.Series, s => s.Id == s3.Id);
        Assert.DoesNotContain(updated.Series, s => s.Id == s1.Id);

        // Fetch to ensure persisted in DB
        var fetched = (await postService.GetByIdAsync(
            new PostLookup { Id = post.Id })).ShouldSucceed().Post;
        Assert.NotNull(fetched);
        Assert.Equal(2, fetched.Series.Count);
        Assert.Contains(fetched.Series, s => s.Id == s2.Id);
        Assert.Contains(fetched.Series, s => s.Id == s3.Id);

        // Update to empty series (remove all series)
        var cleared = (await postService.UpdateAsync(
            UpdatePost(post.Id, null, null, null, null, null, null, null, null, [])))
            .ShouldSucceed().Post;
        Assert.Empty(cleared.Series);

        var fetchedCleared = (await postService.GetByIdAsync(
            new PostLookup { Id = post.Id })).ShouldSucceed().Post;
        Assert.NotNull(fetchedCleared);
        Assert.Empty(fetchedCleared.Series);
    }

    [Fact]
    public async Task public_posts_hide_drafts_and_publish_transition_sets_timestamp()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();
        var title = $"Public visibility {Guid.NewGuid():N}";
        var created = (await service.CreateAsync(
            CreatePost(1, null, title, UniqueSlug(), null, "Content", null, [], false)))
            .ShouldSucceed().Post;

        (await service.GetPublicAsync(new PostLookup { Id = created.Id }))
            .ShouldFail("Published post not found");
        var beforePublish = (await service.ListPublicAsync(
            PublicPostQuery(Search: title), null, null)).ShouldSucceed();
        Assert.Empty(beforePublish.Posts);
        Assert.Equal(0, beforePublish.TotalCount);

        var published = (await service.UpdateAsync(UpdatePost(
            created.Id,
            null,
            null,
            null,
            null,
            null,
            "published",
            null,
            null))).ShouldSucceed().Post;

        Assert.Equal("published", published.Status);
        Assert.NotEmpty(published.PublishedAt);
        Assert.True(DateTime.Parse(published.PublishedAt).ToUniversalTime() <= DateTime.UtcNow);
        await IndexPostsAsync(scope);
        (await service.GetPublicAsync(new PostLookup { Id = created.Id })).ShouldSucceed();
        var afterPublish = (await service.ListPublicAsync(
            PublicPostQuery(Search: title), null, null)).ShouldSucceed();
        Assert.Contains(afterPublish.Posts, post => post.Id == created.Id);
        Assert.Equal(1, afterPublish.TotalCount);
    }

    [Fact]
    public async Task post_interactions_and_comments_only_accept_currently_published_posts()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var postService = scope.ServiceProvider.GetRequiredService<IPostService>();
        var commentService = scope.ServiceProvider.GetRequiredService<ICommentService>();
        var engagementService = scope.ServiceProvider.GetRequiredService<IPostEngagementService>();
        var dbContext = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var created = (await postService.CreateAsync(
            CreatePost(1, null, "Interactions", UniqueSlug(), null, "Content", null, [], false)))
            .ShouldSucceed().Post;

        (await commentService.CreateAsync(
            CreateComment(created.Id, 11, "Draft comment", null), 11))
            .ShouldFail("Published post not found");
        (await engagementService.SaveAsync(
            new PostTarget { Id = created.Id }, 11))
            .ShouldFail("Published post not found");
        (await engagementService.RecordViewAsync(
            new PostTarget { Id = created.Id }, 11, null, null, null))
            .ShouldFail("Published post not found");

        (await postService.UpdateAsync(UpdatePost(
            created.Id, null, null, null, null, null, "published", null, null))).ShouldSucceed();
        var comment = (await commentService.CreateAsync(
            CreateComment(created.Id, 11, "  Useful comment  ", null), 11)).ShouldSucceed();
        Assert.Equal("Useful comment", comment.Content);
        Assert.True((await engagementService.SaveAsync(
            new PostTarget { Id = created.Id }, 11)).ShouldSucceed().Success);
        Assert.True((await engagementService.RecordViewAsync(
            new PostTarget { Id = created.Id }, 11, "127.0.0.1", "test", null))
            .ShouldSucceed().Success);
        await IndexPostsAsync(scope);
        var savedPostIds = (await engagementService.GetSavedPostIdsAsync(
            new SavedPostIdsQuery(), 11)).ShouldSucceed();
        Assert.Contains(created.Id, savedPostIds.PostIds);
        Assert.Contains((await engagementService.ListSavedAsync(
            new UserPostParams { Limit = 20 }, 11)).ShouldSucceed().Posts,
            post => post.Id == created.Id);
        Assert.Contains((await engagementService.ListHistoryAsync(
            new UserPostParams { Limit = 20 }, 11)).ShouldSucceed().Posts,
            post => post.Id == created.Id);
        Assert.Contains((await commentService.ListAsync(SearchComment(created.Id))).ShouldSucceed().Comments,
            item => item.Id == comment.Id);

        var entity = await dbContext.Posts.SingleAsync(post => post.Id == created.Id);
        entity.PublishedAt = DateTime.UtcNow.AddHours(1);
        await dbContext.SaveChangesAsync();

        (await commentService.CreateAsync(
            CreateComment(created.Id, 12, "Future comment", null), 12))
            .ShouldFail("Published post not found");
        (await engagementService.SaveAsync(
            new PostTarget { Id = created.Id }, 12))
            .ShouldFail("Published post not found");
        (await engagementService.RecordViewAsync(
            new PostTarget { Id = created.Id }, 12, null, null, null))
            .ShouldFail("Published post not found");
    }

    [Fact]
    public async Task admin_list_reports_total_count_and_reading_time_is_recalculated()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IPostService>();
        var dbContext = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var longContent = string.Join(' ', Enumerable.Repeat("word", 450));
        var created = (await service.CreateAsync(
            CreatePost(1, null, "Reading time", UniqueSlug(), null, longContent, null, [], false)))
            .ShouldSucceed().Post;
        Assert.Equal(3, created.ReadingTimeMinutes);

        var updated = (await service.UpdateAsync(UpdatePost(
            created.Id,
            null,
            null,
            null,
            null,
            string.Join(' ', Enumerable.Repeat("word", 50)),
            null,
            null,
            null))).ShouldSucceed().Post;
        Assert.Equal(1, updated.ReadingTimeMinutes);

        var list = (await service.ListAsync(SearchPost(null, null, 5))).ShouldSucceed();
        Assert.Equal(await dbContext.Posts.LongCountAsync(), list.TotalCount);
    }

    private static async Task IndexPostsAsync(IServiceScope scope)
    {
        var searchService = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        await searchService.IndexToElsAsync(await searchService.GetAggregateDataAsync(null, int.MaxValue));
        await searchService.RefreshAsync();
    }
}
