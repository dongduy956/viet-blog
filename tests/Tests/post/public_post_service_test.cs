using Contracts.Common;
using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Post.Application.Services;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Post.Infrastructure.Persistence;
using Google.Protobuf.WellKnownTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public class public_post_service_test(host_post host)
{
    private static long uniqueId = DateTime.UtcNow.Ticks;

    private static PublicPostParams PublicPostQuery(
        string? Before = null,
        string? After = null,
        int Limit = 20,
        string? Search = null,
        long? CategoryId = null,
        string? CategorySlug = null,
        long? AuthorId = null,
        long? TagId = null,
        string? TagSlug = null,
        long? SeriesId = null,
        bool? IsFeatured = null,
        int? MinReadingTime = null,
        int? MaxReadingTime = null,
        string? SortBy = null,
        List<string>? CategorySlugs = null,
        List<string>? TagSlugs = null,
        string? PublishedSince = null,
        List<string>? ReadingTimeRanges = null)
    {
        var request = new PublicPostParams
        {
            Before = Before ?? string.Empty,
            After = After ?? string.Empty,
            Limit = Limit,
            Search = Search ?? string.Empty,
            CategoryId = CategoryId ?? 0,
            CategorySlug = CategorySlug ?? string.Empty,
            AuthorId = AuthorId ?? 0,
            TagId = TagId ?? 0,
            TagSlug = TagSlug ?? string.Empty,
            SeriesId = SeriesId ?? 0,
            MinReadingTime = MinReadingTime ?? 0,
            MaxReadingTime = MaxReadingTime ?? 0,
            SortBy = SortBy ?? string.Empty,
            PublishedSince = PublishedSince ?? string.Empty
        };
        if (IsFeatured.HasValue) request.IsFeatured = IsFeatured.Value;
        if (CategorySlugs != null) request.CategorySlugs.AddRange(CategorySlugs);
        if (TagSlugs != null) request.TagSlugs.AddRange(TagSlugs);
        if (ReadingTimeRanges != null) request.ReadingTimeRanges.AddRange(ReadingTimeRanges);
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

    private static CommentParams SearchComment(
        long postId,
        string? Before = null,
        string? After = null,
        int Limit = 20) => new()
        {
            PostId = postId,
            Before = Before ?? string.Empty,
            After = After ?? string.Empty,
            Limit = Limit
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

    [Fact]
    public async Task unsave_removes_only_current_users_saved_post_and_is_idempotent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPostEngagementService>();
        var post = Post();
        var currentUserId = UniqueId();
        var otherUserId = UniqueId();
        database.Posts.Add(post);
        await database.SaveChangesAsync();
        database.SavedPosts.AddRange(
            new SavedPostEntity { UserId = currentUserId, PostId = post.Id, SavedAt = DateTime.UtcNow },
            new SavedPostEntity { UserId = otherUserId, PostId = post.Id, SavedAt = DateTime.UtcNow });
        await database.SaveChangesAsync();

        Assert.True((await service.UnsaveAsync(
            new PostTarget { Id = post.Id }, currentUserId)).ShouldSucceed().Success);
        Assert.True((await service.UnsaveAsync(
            new PostTarget { Id = post.Id }, currentUserId)).ShouldSucceed().Success);
        var saved = Assert.Single(await database.SavedPosts.Where(item => item.PostId == post.Id).ToListAsync());
        Assert.Equal(otherUserId, saved.UserId);
        Assert.False((await service.UnsaveAsync(
            new PostTarget { Id = post.Id }, 0)).IsSuccess);
        Assert.Single(await database.SavedPosts.Where(item => item.PostId == post.Id).ToListAsync());
    }

    [Theory]
    [InlineData(true, "savedBy", "savedAt")]
    [InlineData(false, "viewedBy", "viewedAt")]
    public async Task user_post_lists_use_nested_elasticsearch_filter_and_preserve_progress(
        bool saved,
        string path,
        string dateField)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var posts = new[] { Post(), Post(), Post() };
        var currentUserId = UniqueId();
        var otherUserId = UniqueId();
        var now = DateTime.UtcNow;
        database.Posts.AddRange(posts);
        await database.SaveChangesAsync();
        database.PostViews.AddRange(
            View(posts[0].Id, currentUserId, 50, now.AddMinutes(-2)),
            View(posts[0].Id, currentUserId, 80, now.AddMinutes(-1)),
            View(posts[0].Id, otherUserId, 100, now),
            View(posts[1].Id, currentUserId, 0, now),
            View(posts[2].Id, currentUserId, 0, now.AddMinutes(-3)));
        database.SavedPosts.AddRange(
            new SavedPostEntity { UserId = currentUserId, PostId = posts[0].Id, SavedAt = now.AddMinutes(-1) },
            new SavedPostEntity { UserId = currentUserId, PostId = posts[1].Id, SavedAt = now },
            new SavedPostEntity { UserId = currentUserId, PostId = posts[2].Id, SavedAt = now.AddMinutes(-2) });
        await database.SaveChangesAsync();
        var search = new RecordingPostSearch
        {
            Result = SearchTestResults.Page(posts[1].Id, posts[0].Id, posts[2].Id) with { Hits = null }
        };
        var service = CreateEngagementService(scope.ServiceProvider, search);
        var request = new UserPostParams { Limit = 2, CategorySlug = "health" };

        var result = saved
            ? (await service.ListSavedAsync(request, currentUserId)).ShouldSucceed()
            : (await service.ListHistoryAsync(request, currentUserId)).ShouldSucceed();

        Assert.Equal([posts[1].Id, posts[0].Id], result.Posts.Select(post => post.Id));
        Assert.Equal(80, result.Posts.Single(post => post.Id == posts[0].Id).ReadingProgress);
        Assert.Equal(1, result.Posts.Single(post => post.Id == posts[0].Id).SaveCount);
        Assert.NotNull(result.After);
        Assert.Contains(path + ".userId", search.Request.GetProperty("query").GetRawText());
        Assert.Contains("health", search.Request.GetProperty("query").GetRawText());
        var sort = search.Request.GetProperty("sort")[0].GetProperty(path + "." + dateField);
        Assert.Equal(path, sort.GetProperty("nested").GetProperty("path").GetString());
        Assert.False((await service.ListSavedAsync(request, 0)).IsSuccess);
        Assert.False((await service.ListHistoryAsync(request, 0)).IsSuccess);
        Assert.Equal(1, search.Calls);
    }

    [Theory]
    [InlineData(true, "id")]
    [InlineData(false, "slug")]
    public async Task get_public_resolves_published_post_by_elasticsearch(bool byId, string field)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var post = Post();
        database.Posts.Add(post);
        await database.SaveChangesAsync();
        var search = new RecordingPostSearch { Result = SearchTestResults.Page(post.Id) };
        var service = CreatePostService(scope.ServiceProvider, search);

        var result = (await service.GetPublicAsync(new PostLookup
        {
            Id = byId ? post.Id : 0,
            Slug = byId ? string.Empty : post.Slug
        })).ShouldSucceed().Post;

        Assert.NotNull(result);
        Assert.Equal(post.Id, result.Id);
        Assert.Equal(1, search.Request.GetProperty("size").GetInt32());
        Assert.Contains(field, search.Request.GetProperty("query").GetRawText());
        Assert.Contains("publishedAt", search.Request.GetProperty("query").GetRawText());
        Assert.Contains("published", search.Request.GetProperty("query").GetRawText());
    }

    [Fact]
    public async Task public_posts_do_not_leak_stale_index_drafts_scheduled_or_deleted_posts()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var draft = Post();
        draft.Status = "draft";
        var scheduled = Post();
        scheduled.PublishedAt = DateTime.UtcNow.AddDays(1);
        var deleted = Post();
        deleted.DeletedAt = DateTime.UtcNow;
        database.Posts.AddRange(draft, scheduled, deleted);
        await database.SaveChangesAsync();
        var search = new RecordingPostSearch
        {
            Result = SearchTestResults.Page(draft.Id, scheduled.Id, deleted.Id)
        };
        var service = CreatePostService(scope.ServiceProvider, search);

        Assert.Empty((await service.ListPublicAsync(
            PublicPostQuery(), null, null)).ShouldSucceed().Posts);
        foreach (var postId in new[] { draft.Id, scheduled.Id, deleted.Id })
        {
            search.Result = SearchTestResults.Page(postId);
            (await service.GetPublicAsync(
                new PostLookup { Id = postId })).ShouldFail("Published post not found");
        }

        var calls = search.Calls;
        (await service.GetPublicAsync(new PostLookup())).ShouldFail("Published post not found");
        Assert.Equal(calls, search.Calls);
    }

    [Theory]
    [InlineData("newest", "publishedAt", "desc")]
    [InlineData("oldest", "publishedAt", "asc")]
    [InlineData("popular", "viewCount", "desc")]
    [InlineData("reading-time", "readingTimeMinutes", "asc")]
    [InlineData("relevance", "publishedAt", "desc")]
    public async Task public_search_retains_filters_and_stable_sort(string sortBy, string field, string order)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var search = new RecordingPostSearch();
        var service = CreatePostService(scope.ServiceProvider, search);

        (await service.ListPublicAsync(PublicPostQuery(
            Search: "health",
            CategoryId: 1,
            CategorySlug: "parent",
            AuthorId: 2,
            TagId: 3,
            TagSlug: "tag",
            SeriesId: 4,
            IsFeatured: true,
            MinReadingTime: 2,
            MaxReadingTime: 15,
            SortBy: sortBy,
            CategorySlugs: ["child"],
            TagSlugs: ["tag-two"],
            PublishedSince: "7d",
            ReadingTimeRanges: ["<5", ">10"]), null, null)).ShouldSucceed();

        var query = search.Request.GetProperty("query").GetRawText();
        foreach (var filter in new[]
                 {
                     "categoryId", "categorySlugs", "authorId", "tagIds", "tagSlugs", "seriesIds",
                     "isFeatured", "readingTimeMinutes", "publishedAt", "tagNamesExact", "health"
                 })
            Assert.Contains(filter, query);
        Assert.Equal(order, search.Request.GetProperty("sort")[0].GetProperty(field).GetProperty("order").GetString());
        Assert.True(search.Request.GetProperty("track_total_hits").GetBoolean());
    }

    [Fact]
    public async Task public_cursor_is_added_to_query_and_total_is_recounted_without_cursor()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var posts = new[] { Post(), Post(), Post() };
        database.Posts.AddRange(posts);
        await database.SaveChangesAsync();
        var search = new RecordingPostSearch();
        search.Results.Enqueue(SearchTestResults.Page(posts[2].Id, posts[1].Id, posts[0].Id) with { Hits = null });
        var service = CreatePostService(scope.ServiceProvider, search);
        var first = (await service.ListPublicAsync(
            PublicPostQuery(Limit: 2), null, null)).ShouldSucceed();
        Assert.NotNull(first.After);
        var requestIndex = search.Requests.Count;
        search.Results.Enqueue(SearchTestResults.Page() with { Total = 9 });
        search.Results.Enqueue(SearchTestResults.Page(posts[2].Id, posts[1].Id, posts[0].Id) with { Hits = null });

        var result = (await service.ListPublicAsync(
            PublicPostQuery(After: first.After, Limit: 2), null, null)).ShouldSucceed();

        Assert.Equal(9, result.TotalCount);
        Assert.Equal(3, search.Calls);
        var countRequest = search.Requests[requestIndex];
        Assert.Equal(0, countRequest.GetProperty("size").GetInt32());
        Assert.DoesNotContain($"\"lt\":{posts[1].Id}", countRequest.GetProperty("query").GetRawText());
        var pageRequest = search.Requests[requestIndex + 1];
        Assert.False(pageRequest.TryGetProperty("search_after", out _));
        var query = pageRequest.GetProperty("query").GetRawText();
        Assert.Contains("\"lt\":", query);
        Assert.Contains($"\"lt\":{posts[1].Id}", query);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task admin_search_builds_all_filters_and_recounts_without_cursor(bool before)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var createdAt = DateTime.UtcNow.AddDays(-2);
        var posts = new[] { Post(), Post(), Post() };
        for (var index = 0; index < posts.Length; index++)
            posts[index].CreatedAt = createdAt.AddMinutes(index);
        database.Posts.AddRange(posts);
        await database.SaveChangesAsync();
        var search = new RecordingPostSearch();
        search.Results.Enqueue(SearchTestResults.Page(posts[2].Id, posts[1].Id, posts[0].Id));
        search.Results.Enqueue(SearchTestResults.Page() with { Total = 9 });
        var service = CreatePostService(scope.ServiceProvider, search);
        var cursor = CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = createdAt.AddHours(1).Ticks,
            LastId = UniqueId()
        });
        var request = SearchPost(
            Before: before ? cursor : null,
            After: before ? null : cursor,
            Limit: 2,
            Search: "health",
            AuthorIds: [99],
            CategoryIds: [10],
            Statuses: ["published"],
            IsFeatured: true,
            TagIds: [20],
            SeriesIds: [30],
            CreatedAtFrom: createdAt.AddDays(-2),
            CreatedAtTo: createdAt.AddDays(2),
            PublishedAtFrom: createdAt.AddDays(-3),
            PublishedAtTo: createdAt.AddDays(3));

        var result = (await service.ListAsync(request)).ShouldSucceed();

        Assert.Equal(2, result.Posts.Count);
        Assert.Equal(9, result.TotalCount);
        Assert.Equal(2, search.Calls);
        var pageRequest = search.Requests[0];
        var pageQuery = pageRequest.GetProperty("query").GetRawText();
        foreach (var filter in new[]
                 {
                     "title", "authorId", "categoryId", "status", "isFeatured", "tagIds", "seriesIds",
                     "createdAt", "publishedAt"
                 })
            Assert.Contains(filter, pageQuery);
        Assert.Contains(before ? "\"gt\":" : "\"lt\":", pageQuery);
        var countRequest = search.Requests[1];
        Assert.Equal(0, countRequest.GetProperty("size").GetInt32());
        var countQuery = countRequest.GetProperty("query").GetRawText();
        Assert.DoesNotContain("\"gt\":", countQuery);
        Assert.DoesNotContain("\"lt\":", countQuery);
    }

    [Fact]
    public async Task comments_keyset_paginates_forward_and_backwards_with_equal_timestamps()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ICommentService>();
        var post = Post();
        database.Posts.Add(post);
        await database.SaveChangesAsync();
        var now = DateTime.UtcNow;
        var comments = Enumerable.Range(1, 5).Select(ordinal => new CommentEntity
        {
            PostId = post.Id,
            Content = $"Comment {ordinal}",
            Status = "approved",
            CreatedAt = now,
            UpdatedAt = now
        }).ToArray();
        database.Comments.AddRange(comments);
        database.Comments.Add(new CommentEntity
        {
            PostId = post.Id,
            Content = "Pending",
            Status = "pending",
            CreatedAt = now,
            UpdatedAt = now
        });
        await database.SaveChangesAsync();

        var first = (await service.ListAsync(SearchComment(post.Id, Limit: 2))).ShouldSucceed();
        var second = (await service.ListAsync(
            SearchComment(post.Id, After: first.After, Limit: 2))).ShouldSucceed();
        var last = (await service.ListAsync(
            SearchComment(post.Id, After: second.After, Limit: 2))).ShouldSucceed();
        var previous = (await service.ListAsync(
            SearchComment(post.Id, Before: last.Before, Limit: 2))).ShouldSucceed();
        var beginning = (await service.ListAsync(
            SearchComment(post.Id, Before: previous.Before, Limit: 2))).ShouldSucceed();

        Assert.Equal(comments.Take(2).Select(comment => comment.Id), first.Comments.Select(comment => comment.Id));
        Assert.Equal(comments.Skip(2).Take(2).Select(comment => comment.Id), second.Comments.Select(comment => comment.Id));
        Assert.Equal([comments[4].Id], last.Comments.Select(comment => comment.Id));
        Assert.Empty(last.After);
        Assert.Equal(comments.Skip(2).Take(2).Select(comment => comment.Id), previous.Comments.Select(comment => comment.Id));
        Assert.Equal(comments.Take(2).Select(comment => comment.Id), beginning.Comments.Select(comment => comment.Id));
        Assert.Empty(beginning.Before);
        Assert.Equal(5, previous.TotalCount);
        var invalidResult = await service.ListAsync(
            SearchComment(post.Id, first.After, second.After));
        invalidResult.ShouldFail("Use either before or after, not both.");
    }

    [Fact]
    public async Task comment_create_rejects_invalid_content_and_cross_post_parent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ICommentService>();
        var firstPost = Post();
        var secondPost = Post();
        database.Posts.AddRange(firstPost, secondPost);
        await database.SaveChangesAsync();
        var parent = new CommentEntity
        {
            PostId = secondPost.Id,
            UserId = UniqueId(),
            Content = "Other post comment",
            Status = "approved",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        database.Comments.Add(parent);
        await database.SaveChangesAsync();
        var userId = UniqueId();

        (await service.CreateAsync(
            CreateComment(firstPost.Id, userId, "   ", null), userId)).ShouldFail("Comment content is required");
        (await service.CreateAsync(
            CreateComment(firstPost.Id, userId, new string('x', 5_001), null), userId)).ShouldFail("Comment content is too long");
        (await service.CreateAsync(
            CreateComment(firstPost.Id, userId, "Valid content", parent.Id), userId)).ShouldFail("Parent comment not found");
        var reply = (await service.CreateAsync(
            CreateComment(secondPost.Id, userId, "  Valid reply  ", parent.Id), userId)).ShouldSucceed();

        Assert.Empty(await database.Comments.Where(comment => comment.PostId == firstPost.Id).ToListAsync());
        var savedReply = await database.Comments.SingleAsync(comment => comment.Id == reply.Id);
        Assert.Equal(parent.Id, savedReply.ParentId);
        Assert.Equal("Valid reply", reply.Content);
    }

    [Fact]
    public async Task admin_comments_support_filters_moderation_and_soft_delete()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ICommentService>();
        var post = Post();
        database.Posts.Add(post);
        await database.SaveChangesAsync();
        var marker = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        var comments = new[]
        {
            new CommentEntity
            {
                PostId = post.Id,
                UserId = UniqueId(),
                Content = $"{marker} pending",
                Status = "pending",
                CreatedAt = now,
                UpdatedAt = now
            },
            new CommentEntity
            {
                PostId = post.Id,
                UserId = UniqueId(),
                Content = $"{marker} approved",
                Status = "approved",
                CreatedAt = now.AddMinutes(-1),
                UpdatedAt = now.AddMinutes(-1)
            },
            new CommentEntity
            {
                PostId = post.Id,
                UserId = UniqueId(),
                Content = $"{marker} spam",
                Status = "spam",
                CreatedAt = now.AddMinutes(-2),
                UpdatedAt = now.AddMinutes(-2)
            }
        };
        database.Comments.AddRange(comments);
        await database.SaveChangesAsync();

        var firstPage = (await service.ListAdminAsync(new AdminCommentParams
        {
            PostId = post.Id,
            Search = marker,
            Limit = 2
        })).ShouldSucceed();
        var secondPage = (await service.ListAdminAsync(new AdminCommentParams
        {
            PostId = post.Id,
            Search = marker,
            After = firstPage.After,
            Limit = 2
        })).ShouldSucceed();
        var pending = (await service.ListAdminAsync(new AdminCommentParams
        {
            PostId = post.Id,
            Status = "pending",
            Limit = 20
        })).ShouldSucceed();

        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal(comments.Take(2).Select(comment => comment.Id), firstPage.Comments.Select(comment => comment.Id));
        Assert.Equal([comments[2].Id], secondPage.Comments.Select(comment => comment.Id));
        Assert.Equal(post.Title, firstPage.Comments[0].PostTitle);
        Assert.Equal(post.Slug, firstPage.Comments[0].PostSlug);
        Assert.Equal(comments[0].Id, Assert.Single(pending.Comments).Id);

        var updated = (await service.UpdateStatusAsync(new CommentStatusUpdate
        {
            Id = comments[0].Id,
            Status = "approved"
        })).ShouldSucceed();
        Assert.Equal("approved", updated.Comment.Status);
        Assert.Equal(2, (await service.ListAsync(SearchComment(post.Id))).ShouldSucceed().TotalCount);

        var batchUpdated = (await service.UpdateStatusesAsync(new CommentBatchStatusUpdate
        {
            Ids = { comments[1].Id, comments[2].Id },
            Status = "rejected"
        })).ShouldSucceed();
        Assert.Equal(2, batchUpdated.UpdatedCount);
        (await service.UpdateStatusAsync(new CommentStatusUpdate
        {
            Id = comments[0].Id,
            Status = "invalid"
        })).ShouldFail("Comment status must be pending, approved, spam, or rejected.");

        Assert.True((await service.DeleteAsync(new CommentLookup
        {
            Id = comments[0].Id
        })).ShouldSucceed().Success);
        var deleted = (await service.DeleteManyAsync(new BatchDeletion
        {
            Ids = { comments[1].Id, comments[2].Id }
        })).ShouldSucceed();
        Assert.Equal(2, deleted.DeletedCount);
        Assert.Equal(3, await database.Comments.IgnoreQueryFilters()
            .CountAsync(comment => comment.PostId == post.Id && comment.DeletedAt != null));
    }

    [Fact]
    public async Task overview_queries_database_directly_and_calculates_statistics()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPublicContentService>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var now = DateTime.UtcNow;
        var parent = new CategoryEntity
        {
            Name = $"Parent {suffix}",
            Slug = $"parent-{suffix}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var child = new CategoryEntity
        {
            Name = $"Child {suffix}",
            Slug = $"child-{suffix}",
            Parent = parent,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var tag = new TagEntity
        {
            Name = $"Tag {suffix}",
            Slug = $"tag-{suffix}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        database.Categories.AddRange(parent, child);
        database.Tags.Add(tag);
        await database.SaveChangesAsync();
        var authorId = UniqueId();
        var publishedAt = DateTime.UtcNow.AddHours(-1);
        database.Posts.AddRange(
            Post(authorId, child, [tag], "published", publishedAt, 4, 3),
            Post(authorId, child, [tag], "published", publishedAt, 8, 5),
            Post(UniqueId(), null, [], "published", publishedAt, 11, 7),
            Post(UniqueId(), child, [tag], "draft", null, 4, 100));
        await database.SaveChangesAsync();

        var result = (await service.GetOverviewAsync(new ContentOverviewQuery
        {
            CategorySlug = parent.Slug
        })).ShouldSucceed();

        Assert.Equal(2, result.TotalPosts);
        Assert.Equal(1, result.TotalAuthors);
        Assert.Equal(8, result.TotalViews);
        Assert.Equal(2, result.Categories.Single(category => category.Id == parent.Id).PostCount);
        Assert.Equal(1, result.Categories.Single(category => category.Id == parent.Id).AuthorCount);
        Assert.Equal(2, result.Tags.Single(item => item.Id == tag.Id).PostCount);
        Assert.Equal(1, result.Facets.Single(facet => facet.Key == "<5").PostCount);
        Assert.Equal(1, result.Facets.Single(facet => facet.Key == "5-10").PostCount);
        Assert.Equal(0, result.Facets.Single(facet => facet.Key == ">10").PostCount);
    }

    private static PostService CreatePostService(IServiceProvider services, RecordingPostSearch search) =>
        new(
            services.GetRequiredService<IPostUnitOfWork>(),
            search,
            new TestExportRelationResolver());

    private static PostEngagementService CreateEngagementService(
        IServiceProvider services,
        RecordingPostSearch search)
    {
        var unitOfWork = services.GetRequiredService<IPostUnitOfWork>();
        return new PostEngagementService(
            unitOfWork,
            new PostService(unitOfWork, search, new TestExportRelationResolver()));
    }

    private static PostEntity Post() => Post(UniqueId(), null, [], "published", DateTime.UtcNow.AddHours(-1), 0, 0);

    private static PostEntity Post(
        long authorId,
        CategoryEntity? category,
        ICollection<TagEntity> tags,
        string status,
        DateTime? publishedAt,
        int readingTimeMinutes,
        long viewCount)
    {
        var suffix = Guid.NewGuid().ToString("N");
        return new PostEntity
        {
            AuthorId = authorId,
            Category = category,
            Tags = tags,
            Title = $"Post {suffix[..8]}",
            Slug = $"post-{suffix}",
            Content = "Content",
            Status = status,
            PublishedAt = publishedAt,
            ReadingTimeMinutes = readingTimeMinutes,
            ViewCount = viewCount,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    private static PostViewEntity View(long postId, long viewerId, int progress, DateTime viewedAt) => new()
    {
        PostId = postId,
        ViewerId = viewerId,
        ReadingProgress = progress,
        ViewedAt = viewedAt
    };

    private static long UniqueId() => Interlocked.Increment(ref uniqueId);
}
