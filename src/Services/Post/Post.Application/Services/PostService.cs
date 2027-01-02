using Contracts.Common;
using Contracts.Protos.Imports;
using Contracts.Protos.Post;
using Contracts.Results;
using Elasticsearch;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Post.Infrastructure.Sinks;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Post.Application.Services;

public class PostService(
    IPostUnitOfWork uow,
    IPostSearchService postSearchService,
    IExportRelationResolver relations,
    ICurrentUser? currentUser = null) : IPostService
{
    private const int KeptRevisions = 50;

    public async Task<ServiceResult<PostDetail>> GetByIdAsync(
        PostLookup request,
        CancellationToken cancellationToken = default)
    {
        var post = await uow.Posts.Query()
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Tags)
            .Include(p => p.Series)
            .FirstOrDefaultAsync(p => p.Id == request.Id && p.DeletedAt == null, cancellationToken);
        return post == null
            ? ServiceResult<PostDetail>.Failure(ServiceError.NotFound("Post not found", "post_not_found"))
            : ServiceResult<PostDetail>.Success(new PostDetail { Post = ToMessage(post) });
    }

    public async Task<ServiceResult<PostDetail>> GetPublicAsync(
        PostLookup request,
        CancellationToken cancellationToken = default)
    {
        if (request.Id <= 0 && string.IsNullOrWhiteSpace(request.Slug))
            return ServiceResult<PostDetail>.Failure(
                ServiceError.NotFound("Published post not found", "post_not_found"));
        var now = DateTime.UtcNow;
        var filters = PublicPostSearchQuery.PublishedFilters(now);
        filters.Add(request.Id > 0
            ? ElasticsearchQuery.Term("id", request.Id)
            : ElasticsearchQuery.Term("slug", request.Slug.Trim()));
        var result = await postSearchService.SearchAsync(new
        {
            size = 1,
            query = ElasticsearchQuery.Bool(filter: filters)
        }, cancellationToken: cancellationToken);
        // The caller compares the slug of the answer with the one it asked for and redirects.
        var postId = result.Ids.Count > 0
            ? result.Ids[0]
            : request.Id > 0
                ? 0
                : await uow.PostSlugRedirects.Query().AsNoTracking()
                    .Where(redirect => redirect.Slug == request.Slug.Trim())
                    .Select(redirect => redirect.PostId).FirstOrDefaultAsync(cancellationToken);
        if (postId == 0)
            return ServiceResult<PostDetail>.Failure(
                ServiceError.NotFound("Published post not found", "post_not_found"));
        var post = await uow.Posts.Query().AsNoTracking().AsSplitQuery()
            .Include(post => post.Category).Include(post => post.Tags).Include(post => post.Series)
            .FirstOrDefaultAsync(post => post.Id == postId, cancellationToken);
        if (post == null || post.Status != "published" || post.PublishedAt == null || post.PublishedAt > now)
            return ServiceResult<PostDetail>.Failure(
                ServiceError.NotFound("Published post not found", "post_not_found"));
        var model = ToMessage(post);
        model.SaveCount = await uow.SavedPosts.Query().LongCountAsync(saved => saved.PostId == post.Id, cancellationToken);
        return ServiceResult<PostDetail>.Success(new PostDetail { Post = model });
    }

    public static ServiceError PublishPermissionRequired { get; } = ServiceError.Forbidden(
        "Changing the publication status of a post needs the publish permission", "publish_permission_required");

    public static ServiceError OwnPostsOnly { get; } = ServiceError.Forbidden(
        "Changing the post of another author needs the publish permission", "post_of_another_author");

    public async Task<bool> BelongToAsync(
        IReadOnlyCollection<long> postIds,
        long userId,
        CancellationToken cancellationToken = default) =>
        !await uow.Posts.Query().IgnoreQueryFilters().AnyAsync(
            post => postIds.Contains(post.Id) && post.AuthorId != userId, cancellationToken);

    public async Task<bool> ChangesStatusAsync(
        string status,
        long? postId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(status)) return false;
        status = status.Trim().ToLowerInvariant();
        return postId == null ? status != "draft" : await uow.Posts.Query().AnyAsync(
            post => post.Id == postId && post.DeletedAt == null && post.Status != status, cancellationToken);
    }

    public async Task<ServiceResult<PostDetail>> CreateAsync(
        PostCreation request,
        CancellationToken cancellationToken = default)
    {
        var status = string.IsNullOrWhiteSpace(request.Status) ? "draft" : request.Status.Trim().ToLowerInvariant();
        if (status is not ("draft" or "published" or "archived"))
            return ServiceResult<PostDetail>.Failure(
                ServiceError.Validation("Unsupported post status", "status", "unsupported_post_status"));
        if (ValidateSeo(request.SeoTitle, request.SeoDescription) is { } invalidSeo)
            return ServiceResult<PostDetail>.Failure(invalidSeo);
        if (await uow.Posts.Query().IgnoreQueryFilters().AnyAsync(post => post.Slug == request.Slug, cancellationToken))
            return SlugConflict();
        var tags = request.TagIds.Count > 0
            ? await uow.Tags.Query().Where(t => request.TagIds.Contains(t.Id) && t.DeletedAt == null).ToListAsync(cancellationToken)
            : [];

        var series = request.SeriesIds.Count > 0
            ? await uow.Series.Query().Where(s => request.SeriesIds.Contains(s.Id) && s.DeletedAt == null).ToListAsync(cancellationToken)
            : [];

        var post = new Domain.Entities.PostEntity
        {
            AuthorId = request.AuthorId,
            CategoryId = request.CategoryId > 0 ? request.CategoryId : null,
            Title = request.Title,
            Slug = request.Slug,
            Summary = string.IsNullOrEmpty(request.Summary) ? null : request.Summary,
            Content = request.Content,
            ContentType = string.IsNullOrEmpty(request.ContentType) ? "markdown" : request.ContentType,
            Status = status,
            PublishedAt = status == "published" ? PublicationTime(request.PublishAt?.ToDateTime(), null) : null,
            ReadingTimeMinutes = CalculateReadingTime(request.Content),
            IsFeatured = request.IsFeatured,
            CoverMediaId = request.CoverMediaId > 0 ? request.CoverMediaId : null,
            SeoTitle = NullIfBlank(request.SeoTitle),
            SeoDescription = NullIfBlank(request.SeoDescription),
            Tags = tags,
            Series = series,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        post = await uow.Posts.AddAsync(post, cancellationToken);
        await uow.PostRevisions.AddAsync(
            ToRevision(post, 1, currentUser?.UserId is > 0 ? currentUser.UserId : post.AuthorId, post.CreatedAt),
            cancellationToken);
        await ReleaseRedirectAsync(post.Slug, cancellationToken);
        try
        {
            await uow.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsSlugConflict(exception))
        {
            return SlugConflict();
        }
        return ServiceResult<PostDetail>.Success(new PostDetail { Post = ToMessage(post) });
    }

    public async Task<ServiceResult<PostDetail>> UpdateAsync(
        PostUpdate request,
        CancellationToken cancellationToken = default)
    {
        var post = await uow.Posts.Query()
            .Include(p => p.Tags)
            .Include(p => p.Series)
            .FirstOrDefaultAsync(p => p.Id == request.Id && p.DeletedAt == null, cancellationToken);
        if (post == null)
            return ServiceResult<PostDetail>.Failure(
                ServiceError.NotFound("Post not found", "post_not_found"));

        if (ValidateSeo(request.SeoTitle, request.SeoDescription) is { } invalidSeo)
            return ServiceResult<PostDetail>.Failure(invalidSeo);
        if (!string.IsNullOrEmpty(request.Slug) && await uow.Posts.Query().IgnoreQueryFilters()
                .AnyAsync(item => item.Slug == request.Slug && item.Id != request.Id, cancellationToken))
            return SlugConflict();
        var before = ToRevision(post, 0, post.AuthorId, post.UpdatedAt);
        if (!string.IsNullOrEmpty(request.Title)) post.Title = request.Title;
        if (!string.IsNullOrEmpty(request.Slug) && request.Slug != post.Slug)
        {
            await ReleaseRedirectAsync(request.Slug, cancellationToken);
            // Nobody can have a link to a post that was never public.
            if (post.PublishedAt != null)
                await uow.PostSlugRedirects.AddAsync(new PostSlugRedirectEntity
                {
                    Slug = post.Slug,
                    PostId = post.Id,
                    CreatedAt = DateTime.UtcNow
                }, cancellationToken);
            post.Slug = request.Slug;
        }
        if (request.HasCoverMediaId) post.CoverMediaId = request.CoverMediaId > 0 ? request.CoverMediaId : null;
        if (request.HasSeoTitle) post.SeoTitle = NullIfBlank(request.SeoTitle);
        if (request.HasSeoDescription) post.SeoDescription = NullIfBlank(request.SeoDescription);
        if (request.HasSummary) post.Summary = string.IsNullOrEmpty(request.Summary) ? null : request.Summary;
        if (!string.IsNullOrEmpty(request.Content))
        {
            post.Content = request.Content;
            post.ReadingTimeMinutes = CalculateReadingTime(request.Content);
        }
        if (!string.IsNullOrEmpty(request.Status))
        {
            var status = request.Status.Trim().ToLowerInvariant();
            if (status is not ("draft" or "published" or "archived"))
                return ServiceResult<PostDetail>.Failure(
                    ServiceError.Validation("Unsupported post status", "status", "unsupported_post_status"));

            if (status == "draft")
                post.PublishedAt = null;
            post.Status = status;
        }
        if (post.Status == "published")
            post.PublishedAt = PublicationTime(request.PublishAt?.ToDateTime(), post.PublishedAt);
        post.CategoryId = request.CategoryId > 0 ? request.CategoryId : null;
        post.IsFeatured = request.IsFeatured;

        var tags = request.TagIds.Count > 0
            ? await uow.Tags.Query().Where(t => request.TagIds.Contains(t.Id) && t.DeletedAt == null)
                .ToListAsync(cancellationToken)
            : [];
        post.Tags = tags;

        var series = request.SeriesIds.Count > 0
            ? await uow.Series.Query().Where(s => request.SeriesIds.Contains(s.Id) && s.DeletedAt == null)
                .ToListAsync(cancellationToken)
            : [];
        post.Series = series;

        post.UpdatedAt = DateTime.UtcNow;
        await AddRevisionsAsync([(post, before)], currentUser?.UserId is > 0 ? currentUser.UserId : null, cancellationToken);
        try
        {
            await uow.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsSlugConflict(exception))
        {
            return SlugConflict();
        }
        return ServiceResult<PostDetail>.Success(new PostDetail { Post = ToMessage(post) });
    }

    public async Task<ServiceResult<DeletePostResult>> DeleteAsync(
        PostLookup request,
        CancellationToken cancellationToken = default)
    {
        var post = await uow.Posts
            .Where(p => p.Id == request.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (post == null)
            return ServiceResult<DeletePostResult>.Failure(
                ServiceError.NotFound("Post not found", "post_not_found"));
        post.DeletedAt = DateTime.UtcNow;
        post.UpdatedAt = DateTime.UtcNow;
        await uow.Posts.UpdateAsync(post, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<DeletePostResult>.Success(new DeletePostResult { Success = true });
    }

    public async Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default)
    {
        var posts = await uow.Posts.Query()
            .Where(p => request.Ids.Contains(p.Id) && p.DeletedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var post in posts)
        {
            post.DeletedAt = DateTime.UtcNow;
            post.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<BatchDeletionResult>.Success(new BatchDeletionResult
        {
            DeletedCount = posts.Count
        });
    }

    public async Task<ServiceResult<PostCatalog>> ListDeletedAsync(
        DeletedPostsQuery request,
        CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 50, 1, 100);
        var query = uow.Posts.Query().IgnoreQueryFilters().AsNoTracking().Where(post => post.DeletedAt != null);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLower();
            query = query.Where(post => post.Title.ToLower().Contains(search) || post.Slug.ToLower().Contains(search));
        }
        var response = new PostCatalog { TotalCount = await query.LongCountAsync(cancellationToken) };
        var posts = await query.OrderByDescending(post => post.DeletedAt).ThenByDescending(post => post.Id)
            .Take(limit).ToListAsync(cancellationToken);
        foreach (var post in posts)
        {
            var message = ToMessage(post);
            message.Content = string.Empty;
            message.DeletedAt = post.DeletedAt!.Value.ToString("O");
            response.Posts.Add(message);
        }
        await AddAuthorNamesAsync(response.Posts, cancellationToken);
        return ServiceResult<PostCatalog>.Success(response);
    }

    private async Task AddAuthorNamesAsync(IReadOnlyCollection<PostDto> posts, CancellationToken cancellationToken)
    {
        var names = await relations.GetUserNamesAsync(posts.Select(post => post.AuthorId), cancellationToken);
        foreach (var post in posts)
        {
            if (names.TryGetValue(post.AuthorId, out var name))
                post.AuthorName = name;
        }
    }

    public async Task<ServiceResult<PostDetail>> RestoreAsync(
        PostLookup request,
        CancellationToken cancellationToken = default)
    {
        var post = await uow.Posts.Query().IgnoreQueryFilters()
            .FirstOrDefaultAsync(post => post.Id == request.Id && post.DeletedAt != null, cancellationToken);
        if (post == null)
            return ServiceResult<PostDetail>.Failure(
                ServiceError.NotFound("Deleted post not found", "post_not_found"));
        // Back as a draft, so that nothing goes online without somebody reading it again.
        post.DeletedAt = null;
        post.Status = "draft";
        post.PublishedAt = null;
        post.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<PostDetail>.Success(new PostDetail { Post = ToMessage(post) });
    }

    public async Task<ServiceResult<PostRevisionCatalog>> ListRevisionsAsync(
        PostLookup request,
        CancellationToken cancellationToken = default)
    {
        var revisions = await uow.PostRevisions.Query().AsNoTracking()
            .Where(revision => revision.PostId == request.Id)
            .OrderByDescending(revision => revision.RevisionNumber)
            .Select(revision => new PostRevisionDto
            {
                Id = revision.Id,
                PostId = revision.PostId,
                RevisionNumber = revision.RevisionNumber,
                EditorId = revision.EditorId ?? 0,
                Title = revision.Title,
                CreatedAt = revision.CreatedAt.ToString("O")
            }).ToListAsync(cancellationToken);
        var response = new PostRevisionCatalog();
        response.Revisions.AddRange(revisions);
        try
        {
            var names = await relations.GetUserNamesAsync(
                revisions.Select(revision => revision.EditorId), cancellationToken);
            foreach (var revision in revisions)
                revision.EditorName = names.GetValueOrDefault(revision.EditorId) ?? string.Empty;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The history is still useful without names.
        }
        return ServiceResult<PostRevisionCatalog>.Success(response);
    }

    public async Task<ServiceResult<PostRevisionDetail>> GetRevisionAsync(
        PostRevisionLookup request,
        CancellationToken cancellationToken = default)
    {
        var revision = await uow.PostRevisions.Query().AsNoTracking().FirstOrDefaultAsync(
            revision => revision.Id == request.Id && revision.PostId == request.PostId, cancellationToken);
        return revision == null
            ? ServiceResult<PostRevisionDetail>.Failure(
                ServiceError.NotFound("Post revision not found", "post_revision_not_found"))
            : ServiceResult<PostRevisionDetail>.Success(new PostRevisionDetail
            {
                Revision = new PostRevisionDto
                {
                    Id = revision.Id,
                    PostId = revision.PostId,
                    RevisionNumber = revision.RevisionNumber,
                    EditorId = revision.EditorId ?? 0,
                    Title = revision.Title,
                    CreatedAt = revision.CreatedAt.ToString("O"),
                    Summary = revision.Summary ?? string.Empty,
                    Content = revision.Content,
                    SeoTitle = revision.SeoTitle ?? string.Empty,
                    SeoDescription = revision.SeoDescription ?? string.Empty
                }
            });
    }

    private static DateTime PublicationTime(DateTime? requested, DateTime? current)
    {
        var now = DateTime.UtcNow;
        if (requested > now) return requested.Value;
        // Asking for a moment that has passed publishes a scheduled post now, and leaves a public one where it is.
        return current == null || requested != null && current > now ? now : current.Value;
    }

    private static string? NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ServiceError? ValidateSeo(string title, string description) =>
        title.Trim().Length > 255
            ? ServiceError.Validation("SEO title cannot exceed 255 characters.", "seoTitle", "seo_title_too_long")
            : description.Trim().Length > 500
                ? ServiceError.Validation(
                    "SEO description cannot exceed 500 characters.", "seoDescription", "seo_description_too_long")
                : null;

    private async Task ReleaseRedirectAsync(string slug, CancellationToken cancellationToken)
    {
        if (await uow.PostSlugRedirects.Query().FirstOrDefaultAsync(item => item.Slug == slug, cancellationToken) is { } redirect)
            await uow.PostSlugRedirects.DeleteAsync(redirect, cancellationToken);
    }

    private static PostRevisionEntity ToRevision(PostEntity post, int number, long? editorId, DateTime createdAt) => new()
    {
        Post = post,
        EditorId = editorId,
        RevisionNumber = number,
        Title = post.Title,
        Slug = post.Slug,
        Summary = post.Summary,
        Content = post.Content,
        ContentType = post.ContentType,
        Status = post.Status,
        SeoTitle = post.SeoTitle,
        SeoDescription = post.SeoDescription,
        CreatedAt = createdAt
    };

    /// <summary>Keeps the new text of each post that changed, and the old text of a post that has no history yet.</summary>
    private async Task AddRevisionsAsync(
        IReadOnlyCollection<(PostEntity Post, PostRevisionEntity Before)> posts,
        long? editorId,
        CancellationToken cancellationToken)
    {
        var changed = posts.Where(item =>
            item.Post.Title != item.Before.Title || item.Post.Summary != item.Before.Summary ||
            item.Post.Content != item.Before.Content || item.Post.SeoTitle != item.Before.SeoTitle ||
            item.Post.SeoDescription != item.Before.SeoDescription).ToArray();
        if (changed.Length == 0) return;

        var ids = changed.Select(item => item.Post.Id).ToArray();
        var numbers = await uow.PostRevisions.Query().Where(revision => ids.Contains(revision.PostId))
            .GroupBy(revision => revision.PostId)
            .Select(group => new { PostId = group.Key, Last = group.Max(revision => revision.RevisionNumber) })
            .ToDictionaryAsync(item => item.PostId, item => item.Last, cancellationToken);
        foreach (var (post, before) in changed)
        {
            var last = numbers.GetValueOrDefault(post.Id);
            if (last == 0)
            {
                before.RevisionNumber = last = 1;
                await uow.PostRevisions.AddAsync(before, cancellationToken);
            }
            await uow.PostRevisions.AddAsync(ToRevision(post, last + 1, editorId, DateTime.UtcNow), cancellationToken);
            var expired = await uow.PostRevisions.Query()
                .Where(revision => revision.PostId == post.Id && revision.RevisionNumber <= last + 1 - KeptRevisions)
                .ToListAsync(cancellationToken);
            foreach (var revision in expired)
                await uow.PostRevisions.DeleteAsync(revision, cancellationToken);
        }
    }

    public async Task<ServiceResult<PostCatalog>> ListAsync(
        PostParams request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.After) && !string.IsNullOrEmpty(request.Before))
            return ServiceResult<PostCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<PostCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        request = request.Clone();
        request.Limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);

        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var (fetchedRecords, totalCount) = HasFilters(request)
            ? await SearchPostsAsync(request, cancellationToken)
            : await ListPostsFromDatabaseAsync(request, cancellationToken);

        string EncodePostCursor(global::Post.Domain.Entities.PostEntity post) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = post.CreatedAt.Ticks,
            LastId = post.Id
        });

        var result = CursorPagination.ProcessPage(fetchedRecords, request.Limit, hasAfter, hasBefore, EncodePostCursor);

        var posts = result.Items.Select(ToMessage).ToArray();
        try
        {
            await AddAuthorNamesAsync(posts, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return ServiceResult<PostCatalog>.Failure(
                ServiceError.Internal(
                    "Unable to resolve post author names.",
                    "post_author_lookup_failed"));
        }

        var response = new PostCatalog
        {
            Before = result.BeforeCursor ?? string.Empty,
            After = result.AfterCursor ?? string.Empty,
            TotalCount = totalCount
        };
        response.Posts.AddRange(posts);
        return ServiceResult<PostCatalog>.Success(response);
    }

    public async Task<ServiceResult<PostCatalog>> ListPublicAsync(
        PublicPostParams request,
        long? savedByUserId,
        long? viewedByUserId,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.Before) && !string.IsNullOrEmpty(request.After))
            return ServiceResult<PostCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var now = DateTime.UtcNow;
        var sort = PublicPostSearchQuery.Sort(request, hasBefore, savedByUserId, viewedByUserId);
        var cursor = hasAfter ? request.After : request.Before;
        PublicPostCursorPayload? cursorPayload;
        try
        {
            cursorPayload = string.IsNullOrEmpty(cursor)
                ? null
                : PublicPostSearchQuery.DecodeCursor(request, cursor, savedByUserId, viewedByUserId);
        }
        catch (ArgumentException)
        {
            return ServiceResult<PostCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "cursor", "invalid_cursor"));
        }
        var baseQuery = PublicPostSearchQuery.Build(request, now, savedByUserId, viewedByUserId);
        var totalCount = cursorPayload == null
            ? 0
            : (await postSearchService.SearchAsync(new
            {
                size = 0,
                track_total_hits = true,
                query = baseQuery
            }, cancellationToken: cancellationToken)).Total;
        var query = cursorPayload == null
            ? baseQuery
            : PublicPostSearchQuery.Build(
                request,
                now,
                cursorPayload,
                hasBefore,
                savedByUserId,
                viewedByUserId);
        var searchResult = await postSearchService.SearchAsync(new
        {
            size = limit + 1,
            track_total_hits = true,
            _source = false,
            query,
            sort
        }, cancellationToken: cancellationToken);
        if (cursorPayload == null)
            totalCount = searchResult.Total;
        var ids = searchResult.Ids.ToList();
        if (ids.Count == 0)
            return ServiceResult<PostCatalog>.Success(new PostCatalog
            {
                TotalCount = totalCount
            });
        var postsById = await uow.Posts.Query().AsNoTracking().AsSplitQuery()
            .Include(post => post.Category).Include(post => post.Tags).Include(post => post.Series)
            .Where(post => ids.Contains(post.Id)).ToDictionaryAsync(post => post.Id, cancellationToken);
        var sortMode = PublicPostSearchQuery.CursorSort(request, savedByUserId, viewedByUserId);
        var activityDates = new Dictionary<long, DateTime>();
        if (sortMode == PublicPostCursorSort.Saved)
            activityDates = await uow.SavedPosts.Query().AsNoTracking()
                .Where(saved => saved.UserId == savedByUserId!.Value && ids.Contains(saved.PostId))
                .ToDictionaryAsync(saved => saved.PostId, saved => saved.SavedAt, cancellationToken);
        else if (sortMode == PublicPostCursorSort.Viewed)
            activityDates = await uow.PostViews.Query().AsNoTracking()
                .Where(view => view.ViewerId == viewedByUserId!.Value && ids.Contains(view.PostId))
                .GroupBy(view => view.PostId)
                .Select(group => new { PostId = group.Key, ViewedAt = group.Max(view => view.ViewedAt) })
                .ToDictionaryAsync(item => item.PostId, item => item.ViewedAt, cancellationToken);

        var items = new List<PublicPostSearchItem>();
        foreach (var id in ids)
        {
            if (!postsById.TryGetValue(id, out var post) || post.Status != "published" ||
                post.PublishedAt == null || post.PublishedAt > now) continue;
            DateTime? activityAt = null;
            if (sortMode is PublicPostCursorSort.Saved or PublicPostCursorSort.Viewed)
            {
                if (!activityDates.TryGetValue(id, out var value)) continue;
                activityAt = value;
            }
            items.Add(new PublicPostSearchItem(post, activityAt));
        }

        string EncodePostCursor(PublicPostSearchItem item)
        {
            var payload = new PublicPostCursorPayload
            {
                Sort = sortMode,
                LastId = item.Post.Id
            };
            switch (sortMode)
            {
                case PublicPostCursorSort.Newest:
                case PublicPostCursorSort.Oldest:
                case PublicPostCursorSort.Relevance:
                    payload.PublishedAtTicks = item.Post.PublishedAt!.Value.Ticks;
                    break;
                case PublicPostCursorSort.Popular:
                    payload.ViewCount = item.Post.ViewCount;
                    payload.PublishedAtTicks = item.Post.PublishedAt!.Value.Ticks;
                    break;
                case PublicPostCursorSort.ReadingTime:
                    payload.ReadingTimeMinutes = item.Post.ReadingTimeMinutes;
                    payload.PublishedAtTicks = item.Post.PublishedAt!.Value.Ticks;
                    break;
                case PublicPostCursorSort.Saved:
                case PublicPostCursorSort.Viewed:
                    payload.ActivityAtTicks = item.ActivityAt!.Value.Ticks;
                    break;
            }
            return CursorHelper.Encode(payload);
        }

        var page = CursorPagination.ProcessPage(items, limit, hasAfter, hasBefore,
            EncodePostCursor, reverse: hasBefore);
        var entities = page.Items.Select(item => item.Post).ToList();
        if (entities.Count == 0)
            return ServiceResult<PostCatalog>.Success(new PostCatalog
            {
                TotalCount = totalCount,
                Before = page.BeforeCursor ?? string.Empty,
                After = page.AfterCursor ?? string.Empty
            });
        var postIds = entities.Select(post => post.Id).ToArray();
        var saves = await uow.SavedPosts.Query().AsNoTracking().Where(saved => postIds.Contains(saved.PostId))
            .GroupBy(saved => saved.PostId).Select(group => new { PostId = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.PostId, item => item.Count, cancellationToken);
        var progress = new Dictionary<long, int>();
        var userId = viewedByUserId ?? savedByUserId;
        if (userId is > 0)
            progress = await uow.PostViews.Query().AsNoTracking()
                .Where(view => view.ViewerId == userId && postIds.Contains(view.PostId))
                .GroupBy(view => view.PostId)
                .Select(group => new { PostId = group.Key, Progress = group.Max(view => view.ReadingProgress) })
                .ToDictionaryAsync(item => item.PostId, item => item.Progress, cancellationToken);
        var models = entities.Select(ToMessage).ToList();
        var activityByPost = page.Items.ToDictionary(item => item.Post.Id, item => item.ActivityAt);
        foreach (var model in models)
        {
            model.ActivityAt = activityByPost[model.Id]?.ToString("O") ?? string.Empty;
            model.SaveCount = saves.GetValueOrDefault(model.Id);
            model.ReadingProgress = progress.GetValueOrDefault(model.Id);
        }
        var response = new PostCatalog
        {
            TotalCount = totalCount,
            Before = page.BeforeCursor ?? string.Empty,
            After = page.AfterCursor ?? string.Empty
        };
        response.Posts.AddRange(models);
        return ServiceResult<PostCatalog>.Success(response);
    }

    public Task<ImportBatchResult> ImportAsync(
        PostImportBatch request,
        CancellationToken cancellationToken = default) =>
        ImportBatchProtocol.ExecuteAsync(
            request,
            request.Context,
            "posts",
            request.Rows.Count,
            uow,
            uow.ImportBatchReceipts,
            (result, token) => ImportRowsAsync(request, result, token),
            cancellationToken);

    private async Task ImportRowsAsync(
        PostImportBatch request,
        ImportBatchResult result,
        CancellationToken cancellationToken)
    {
        var postSlugs = request.Rows.Select(row => row.Slug.Trim()).Distinct().ToArray();
        var existingPosts = await uow.Posts.Query()
            .IgnoreQueryFilters()
            .Include(post => post.Tags)
            .Include(post => post.Series)
            .AsSplitQuery()
            .Where(post => postSlugs.Contains(post.Slug))
            .ToListAsync(cancellationToken);
        var postsBySlug = existingPosts.ToDictionary(post => post.Slug, StringComparer.Ordinal);

        var categorySlugs = request.Rows
            .Select(row => row.CategorySlug.Trim())
            .Where(slug => slug.Length > 0)
            .Distinct()
            .ToArray();
        List<CategoryEntity> importedCategories = categorySlugs.Length == 0
            ? []
            : await uow.Categories.Query()
                .Where(category => categorySlugs.Contains(category.Slug))
                .ToListAsync(cancellationToken);
        var categoriesBySlug = importedCategories.ToDictionary(category => category.Slug, StringComparer.Ordinal);

        var tagSlugs = request.Rows
            .SelectMany(row => row.TagSlugs)
            .Select(slug => slug.Trim())
            .Where(slug => slug.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var normalizedTagSlugs = tagSlugs.Select(slug => slug.ToLower()).ToArray();
        List<TagEntity> importedTags = normalizedTagSlugs.Length == 0
            ? []
            : await uow.Tags.Query()
                .Where(tag => normalizedTagSlugs.Contains(tag.Slug.ToLower()))
                .ToListAsync(cancellationToken);
        var tagsBySlug = importedTags.ToDictionary(tag => tag.Slug, StringComparer.OrdinalIgnoreCase);

        var seriesSlugs = request.Rows
            .SelectMany(row => row.SeriesSlugs)
            .Select(slug => slug.Trim())
            .Where(slug => slug.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var normalizedSeriesSlugs = seriesSlugs.Select(slug => slug.ToLower()).ToArray();
        List<SeriesEntity> importedSeries = normalizedSeriesSlugs.Length == 0
            ? []
            : await uow.Series.Query()
                .Where(series => normalizedSeriesSlugs.Contains(series.Slug.ToLower()))
                .ToListAsync(cancellationToken);
        var seriesBySlug = importedSeries.ToDictionary(series => series.Slug, StringComparer.OrdinalIgnoreCase);
        var newPosts = new List<PostEntity>();
        var changedPosts = new List<(PostEntity Post, PostRevisionEntity Before)>();

        foreach (var row in request.Rows)
        {
            result.Processed++;
            var title = row.Title.Trim();
            var slug = row.Slug.Trim();
            if (row.AuthorId <= 0)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "author_not_found", "author",
                    "Author was not found.");
                continue;
            }
            if (ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "title", title, 255) ||
                ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "slug", slug, 280) ||
                ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "content", row.Content, 2_000_000))
                continue;

            postsBySlug.TryGetValue(slug, out var post);
            if (post?.DeletedAt != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "post_deleted", "slug",
                    "A deleted post already uses this slug and cannot be restored by import.");
                continue;
            }

            // The same rule as in the editor: without the publish permission, only posts of one's own.
            if (!request.MayChangeStatus && request.Context.RequestedBy > 0 &&
                (row.AuthorId != request.Context.RequestedBy ||
                 post != null && post.AuthorId != request.Context.RequestedBy))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, OwnPostsOnly.Code, "author", OwnPostsOnly.Message);
                continue;
            }

            CategoryEntity? category = null;
            var categorySlug = row.CategorySlug.Trim();
            if (categorySlug.Length > 0 && !categoriesBySlug.TryGetValue(categorySlug, out category))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "category_not_found", "category_slug",
                    $"Category '{categorySlug}' was not found.");
                continue;
            }

            var requestedTagSlugs = row.TagSlugs
                .Select(value => value.Trim())
                .Where(value => value.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var missingTag = requestedTagSlugs.FirstOrDefault(value => !tagsBySlug.ContainsKey(value));
            if (missingTag != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "tag_not_found", "tag_slugs",
                    $"Tag '{missingTag}' was not found.");
                continue;
            }

            var requestedSeriesSlugs = row.SeriesSlugs
                .Select(value => value.Trim())
                .Where(value => value.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var missingSeries = requestedSeriesSlugs.FirstOrDefault(value => !seriesBySlug.ContainsKey(value));
            if (missingSeries != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "series_not_found", "series_slugs",
                    $"Series '{missingSeries}' was not found.");
                continue;
            }

            var status = string.IsNullOrWhiteSpace(row.Status)
                ? post?.Status ?? "draft"
                : row.Status.Trim().ToLowerInvariant();
            if (status is not ("draft" or "published" or "archived"))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "unsupported_post_status", "status",
                    "Post status must be draft, published, or archived.");
                continue;
            }
            if (!request.MayChangeStatus && status != (post?.Status ?? "draft"))
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, PublishPermissionRequired.Code, "status",
                    "The person who started the import needs the publish permission to change the status of a post.");
                continue;
            }

            var now = DateTime.UtcNow;
            var tags = requestedTagSlugs.Select(value => tagsBySlug[value]).ToArray();
            var series = requestedSeriesSlugs.Select(value => seriesBySlug[value]).ToArray();
            if (post == null)
            {
                post = new PostEntity
                {
                    AuthorId = row.AuthorId,
                    Category = category,
                    CategoryId = category?.Id,
                    Title = title,
                    Slug = slug,
                    Summary = string.IsNullOrWhiteSpace(row.Summary) ? null : row.Summary.Trim(),
                    Content = row.Content,
                    ContentType = string.IsNullOrWhiteSpace(row.ContentType) ? "markdown" : row.ContentType.Trim(),
                    Status = status,
                    PublishedAt = status == "published" ? now : null,
                    // Followers do not want one message for each row of a file.
                    NotifiedAt = status == "published" ? now : null,
                    ReadingTimeMinutes = CalculateReadingTime(row.Content),
                    IsFeatured = row.HasIsFeatured && row.IsFeatured,
                    Tags = tags.ToList(),
                    Series = series.ToList(),
                    CreatedAt = now,
                    UpdatedAt = now
                };
                newPosts.Add(post);
                postsBySlug.Add(slug, post);
                result.Created++;
                continue;
            }

            if (post.Id > 0 && changedPosts.All(item => item.Post != post))
                changedPosts.Add((post, ToRevision(post, 0, post.AuthorId, post.UpdatedAt)));
            post.AuthorId = row.AuthorId;
            if (categorySlug.Length > 0)
            {
                post.Category = category;
                post.CategoryId = category?.Id;
            }
            post.Title = title;
            post.Summary = string.IsNullOrWhiteSpace(row.Summary) ? null : row.Summary.Trim();
            post.Content = row.Content;
            if (!string.IsNullOrWhiteSpace(row.ContentType))
                post.ContentType = row.ContentType.Trim();
            if (status == "published" && post.PublishedAt == null)
                post.PublishedAt = post.NotifiedAt = now;
            else if (status == "draft")
                post.PublishedAt = null;
            post.Status = status;
            post.ReadingTimeMinutes = CalculateReadingTime(row.Content);
            if (row.HasIsFeatured)
                post.IsFeatured = row.IsFeatured;
            AddRelations(post.Tags, tags, tag => tag.Id);
            AddRelations(post.Series, series, item => item.Id);
            post.UpdatedAt = now;
            result.Updated++;
        }

        if (newPosts.Count > 0)
            await uow.Posts.AddRangeAsync(newPosts, cancellationToken);
        await AddRevisionsAsync(
            changedPosts, request.Context.RequestedBy > 0 ? request.Context.RequestedBy : null, cancellationToken);
    }

    private static void AddRelations<TEntity>(
        ICollection<TEntity> current,
        IEnumerable<TEntity> imported,
        Func<TEntity, long> getId)
    {
        var currentIds = current.Select(getId).ToHashSet();
        foreach (var entity in imported)
        {
            if (currentIds.Add(getId(entity)))
                current.Add(entity);
        }
    }

    private sealed record PublicPostSearchItem(Domain.Entities.PostEntity Post, DateTime? ActivityAt);

    private async Task<(List<Domain.Entities.PostEntity> Posts, long TotalCount)> SearchPostsAsync(
        PostParams request,
        CancellationToken cancellationToken)
    {
        var searchResult = await postSearchService.SearchAsync(new
        {
            size = request.Limit + 1,
            sort = new object[] { new { createdAt = "desc" }, new { id = "desc" } },
            query = BuildQuery(request, includeCursor: true)
        }, cancellationToken: cancellationToken);
        var totalCount = searchResult.Total;
        if (!string.IsNullOrEmpty(request.Before) || !string.IsNullOrEmpty(request.After))
        {
            var countResult = await postSearchService.SearchAsync(new
            {
                size = 0,
                query = BuildQuery(request, includeCursor: false)
            }, cancellationToken: cancellationToken);
            totalCount = countResult.Total;
        }

        var ids = searchResult.Ids.ToList();
        var postsById = await uow.Posts.Query()
            .AsNoTracking()
            .Include(post => post.Category)
            .Include(post => post.Tags)
            .Include(post => post.Series)
            .Where(post => ids.Contains(post.Id) && post.DeletedAt == null)
            .ToDictionaryAsync(post => post.Id, cancellationToken);

        var posts = ids
            .Where(postsById.ContainsKey)
            .Select(id => postsById[id])
            .ToList();

        return (posts, totalCount);
    }

    private async Task<(List<Domain.Entities.PostEntity> Posts, long TotalCount)> ListPostsFromDatabaseAsync(
        PostParams request,
        CancellationToken cancellationToken)
    {
        var baseQuery = uow.Posts.Query()
            .AsNoTracking()
            .Where(post => post.DeletedAt == null);
        var totalCount = await baseQuery.LongCountAsync(cancellationToken);
        IQueryable<Domain.Entities.PostEntity> query = baseQuery
            .Include(post => post.Category)
            .Include(post => post.Tags)
            .Include(post => post.Series);
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;

        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CursorPayload>(cursor);
            var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);

            query = !string.IsNullOrEmpty(request.After)
                ? query.Where(post =>
                    post.CreatedAt < createdAt ||
                    post.CreatedAt == createdAt && post.Id < payload.LastId)
                : query.Where(post =>
                    post.CreatedAt > createdAt ||
                    post.CreatedAt == createdAt && post.Id > payload.LastId);
        }

        var posts = await query
            .OrderByDescending(post => post.CreatedAt)
            .ThenByDescending(post => post.Id)
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken);

        return (posts, totalCount);
    }

    private static bool HasFilters(PostParams request) =>
        !string.IsNullOrWhiteSpace(request.Search) ||
        request.AuthorIds.Count > 0 ||
        request.CategoryIds.Count > 0 ||
        request.Statuses.Count > 0 ||
        request.HasIsFeatured ||
        request.TagIds.Count > 0 ||
        request.SeriesIds.Count > 0 ||
        request.CreatedAtFrom != null ||
        request.CreatedAtTo != null ||
        request.PublishedAtFrom != null ||
        request.PublishedAtTo != null;

    private static Dictionary<string, object?> BuildQuery(PostParams request, bool includeCursor)
    {
        var must = new List<object>();
        var filter = new List<object>();
        if (includeCursor)
        {
            var cursorQuery = BuildCursorQuery(request.Before, request.After);
            if (!cursorQuery.ContainsKey("match_all"))
                must.Add(cursorQuery);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            must.Add(ElasticsearchQuery.MultiMatch(
                request.Search.Trim(),
                ["title", "slug", "summary", "categoryName", "tagNames", "seriesTitles"],
                type: "bool_prefix",
                @operator: request.MatchAllWords ? "and" : null));
        }

        if (request.AuthorIds.Count > 0)
            filter.Add(ElasticsearchQuery.Terms("authorId", request.AuthorIds));
        if (request.CategoryIds.Count > 0)
            filter.Add(ElasticsearchQuery.Terms("categoryId", request.CategoryIds));
        if (request.Statuses.Count > 0)
            filter.Add(ElasticsearchQuery.Terms("status", request.Statuses));
        if (request.HasIsFeatured)
            filter.Add(ElasticsearchQuery.Term("isFeatured", request.IsFeatured));
        if (request.TagIds.Count > 0)
            filter.Add(ElasticsearchQuery.Terms("tagIds", request.TagIds));
        if (request.SeriesIds.Count > 0)
            filter.Add(ElasticsearchQuery.Terms("seriesIds", request.SeriesIds));
        if (request.CreatedAtFrom != null || request.CreatedAtTo != null)
        {
            filter.Add(ElasticsearchQuery.Range(
                "createdAt",
                gte: request.CreatedAtFrom?.ToDateTime(),
                lte: request.CreatedAtTo?.ToDateTime()));
        }
        if (request.PublishedAtFrom != null || request.PublishedAtTo != null)
        {
            filter.Add(ElasticsearchQuery.Range(
                "publishedAt",
                gte: request.PublishedAtFrom?.ToDateTime(),
                lte: request.PublishedAtTo?.ToDateTime()));
        }

        return must.Count == 0 && filter.Count == 0
            ? ElasticsearchQuery.MatchAll()
            : ElasticsearchQuery.Bool(must: must, filter: filter);
    }

    private static Dictionary<string, object?> BuildCursorQuery(string? before, string? after)
    {
        var cursor = !string.IsNullOrEmpty(after) ? after : before;
        if (string.IsNullOrEmpty(cursor)) return ElasticsearchQuery.MatchAll();
        var payload = CursorHelper.Decode<CursorPayload>(cursor);
        var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);
        var isAfter = !string.IsNullOrEmpty(after);
        return ElasticsearchQuery.Should(
            ElasticsearchQuery.Range("createdAt", gt: isAfter ? null : createdAt, lt: isAfter ? createdAt : null),
            ElasticsearchQuery.Filter(ElasticsearchQuery.Term("createdAt", createdAt),
                ElasticsearchQuery.Range("id", gt: isAfter ? null : payload.LastId, lt: isAfter ? payload.LastId : null)));
    }

    private static PostDto ToMessage(PostEntity post)
    {
        var message = new PostDto
        {
            Id = post.Id,
            AuthorId = post.AuthorId,
            CoverMediaId = post.CoverMediaId ?? 0,
            Title = post.Title,
            Slug = post.Slug,
            Summary = post.Summary ?? string.Empty,
            Content = post.Content,
            ContentType = post.ContentType ?? "markdown",
            Status = post.Status,
            ReadingTimeMinutes = post.ReadingTimeMinutes,
            ViewCount = post.ViewCount,
            IsFeatured = post.IsFeatured,
            PublishedAt = post.PublishedAt?.ToString("O") ?? string.Empty,
            CreatedAt = post.CreatedAt.ToString("O"),
            UpdatedAt = post.UpdatedAt.ToString("O"),
            SeoTitle = post.SeoTitle ?? string.Empty,
            SeoDescription = post.SeoDescription ?? string.Empty
        };

        if (post.Category != null)
        {
            message.Category = new CategoryProfileMessage
            {
                Id = post.Category.Id,
                Name = post.Category.Name,
                Slug = post.Category.Slug,
                Description = post.Category.Description ?? string.Empty,
                ParentId = post.Category.ParentId ?? 0,
                ParentName = post.Category.Parent?.Name ?? string.Empty,
                SortOrder = post.Category.SortOrder,
                IsActive = post.Category.IsActive,
                CreatedAt = post.Category.CreatedAt.ToString("O")
            };
        }

        message.Tags.AddRange((post.Tags ?? []).Select(tag => new TagProfileMessage
        {
            Id = tag.Id,
            Name = tag.Name,
            Slug = tag.Slug,
            Description = tag.Description ?? string.Empty,
            IsActive = tag.IsActive,
            CreatedAt = tag.CreatedAt.ToString("O")
        }));
        message.Series.AddRange((post.Series ?? []).Select(series => new SeriesProfileMessage
        {
            Id = series.Id,
            Title = series.Title,
            Slug = series.Slug,
            Description = series.Description ?? string.Empty,
            CoverMediaId = series.CoverMediaId ?? 0,
            IsActive = series.IsActive,
            CreatedAt = series.CreatedAt.ToString("O")
        }));
        return message;
    }

    private static int CalculateReadingTime(string content)
    {
        var wordCount = content.Split(
            [' ', '\t', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
        return Math.Max(1, (int)Math.Ceiling(wordCount / 200d));
    }

    private static ServiceResult<PostDetail> SlugConflict() => ServiceResult<PostDetail>.Failure(
        ServiceError.Conflict("Post slug already taken", "post_slug_taken", "slug"));

    private static bool IsSlugConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_posts_slug" };

    private static bool TryDecodeCursor(string cursor)
    {
        try
        {
            CursorHelper.Decode<CursorPayload>(cursor);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

}
