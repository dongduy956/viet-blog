using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Post.Application.Services;

public class CommentService(
    IPostUnitOfWork uow,
    ICurrentUser currentUser,
    ISiteSettingsReader siteSettings) : ICommentService
{
    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.Ordinal)
    {
        "pending",
        "approved",
        "spam",
        "rejected"
    };

    public async Task<ServiceResult<CreatedComment>> CreateAsync(
        CommentCreation request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        var content = request.Content.Trim();
        if (ValidateContent(content) is { } invalid)
            return ServiceResult<CreatedComment>.Failure(invalid);

        var settings = await siteSettings.GetAsync(cancellationToken);
        if (!settings.CommentsEnabled)
            return ServiceResult<CreatedComment>.Failure(
                ServiceError.Forbidden("Comments are currently closed", "comments_disabled"));

        var now = DateTime.UtcNow;
        if (!await IsPublishedAsync(request.PostId, now, cancellationToken))
            return ServiceResult<CreatedComment>.Failure(
                ServiceError.NotFound("Published post not found", "post_not_found"));

        long? parentId = null;
        if (request.ParentId > 0)
        {
            var parent = await uow.Comments.Query().AsNoTracking().FirstOrDefaultAsync(
                comment => comment.Id == request.ParentId && comment.PostId == request.PostId &&
                    comment.Status == "approved",
                cancellationToken);
            if (parent == null)
                return ServiceResult<CreatedComment>.Failure(
                    ServiceError.NotFound("Parent comment not found", "parent_comment_not_found"));
            // Discussions have one level of replies. An answer to a reply joins the same thread.
            parentId = parent.ParentId ?? parent.Id;
        }

        var entity = new CommentEntity
        {
            PostId = request.PostId,
            ParentId = parentId,
            ReplyToId = parentId.HasValue && request.ParentId != parentId ? request.ParentId : null,
            UserId = userId,
            AuthorName = currentUser is { IsAuthenticated: true } && currentUser.UserId == userId
                ? currentUser.DisplayName : null,
            AuthorEmail = currentUser is { IsAuthenticated: true } && currentUser.UserId == userId
                ? currentUser.Email : null,
            Content = content,
            Status = InitialStatus(settings),
            CreatedAt = now,
            UpdatedAt = now
        };

        await uow.Comments.AddAsync(entity, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<CreatedComment>.Success(new CreatedComment
        {
            Id = entity.Id,
            Content = entity.Content,
            CreatedAt = entity.CreatedAt.ToString("O"),
            Status = entity.Status
        });
    }

    public async Task<ServiceResult<CommentCatalog>> ListAsync(
        CommentParams request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.Before) && !string.IsNullOrEmpty(request.After))
            return ServiceResult<CommentCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<CommentCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        if (!await IsPublishedAsync(request.PostId, DateTime.UtcNow, cancellationToken))
            return ServiceResult<CommentCatalog>.Failure(
                ServiceError.NotFound("Published post not found", "post_not_found"));

        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var (comments, totalCount) = await uow.Comments.ListByPostAsync(
            request.PostId, request.Before, request.After, limit, request.NewestFirst, request.Threaded, cancellationToken);
        string EncodeCursor(CommentEntity comment) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = comment.CreatedAt.Ticks,
            LastId = comment.Id
        });
        var result = CursorPagination.ProcessPage(comments, limit,
            !string.IsNullOrEmpty(request.After), !string.IsNullOrEmpty(request.Before), EncodeCursor,
            reverse: !string.IsNullOrEmpty(request.Before));
        var response = new CommentCatalog
        {
            TotalCount = totalCount,
            Before = result.BeforeCursor ?? string.Empty,
            After = result.AfterCursor ?? string.Empty
        };
        response.Comments.AddRange(result.Items.Select(ToPublicMessage));
        if (request.Threaded)
            await AddRepliesAsync(response.Comments, cancellationToken);
        await AddLikesAsync(
            response.Comments.Concat(response.Comments.SelectMany(comment => comment.Replies)).ToArray(),
            cancellationToken);
        return ServiceResult<CommentCatalog>.Success(response);
    }

    private async Task AddRepliesAsync(
        IReadOnlyCollection<CommentDto> threads,
        CancellationToken cancellationToken)
    {
        var ids = threads.Select(comment => comment.Id).ToArray();
        var replies = (await uow.Comments.Query().AsNoTracking()
            .Where(comment => comment.ParentId != null && ids.Contains(comment.ParentId.Value) &&
                comment.Status == "approved")
            .OrderBy(comment => comment.CreatedAt).ThenBy(comment => comment.Id)
            .ToListAsync(cancellationToken)).ToLookup(comment => comment.ParentId!.Value);
        foreach (var thread in threads)
            thread.Replies.AddRange(replies[thread.Id].Select(ToPublicMessage));
    }

    private async Task AddLikesAsync(IReadOnlyCollection<CommentDto> comments, CancellationToken cancellationToken)
    {
        var ids = comments.Select(comment => comment.Id).ToArray();
        var userId = currentUser is { IsAuthenticated: true } ? currentUser.UserId : 0;
        var likes = await uow.CommentLikes.Query().Where(like => ids.Contains(like.CommentId))
            .GroupBy(like => like.CommentId)
            .Select(group => new { Id = group.Key, Count = group.LongCount(), Mine = group.Any(like => like.UserId == userId) })
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        foreach (var comment in comments)
        {
            if (comment.IsRemoved || !likes.TryGetValue(comment.Id, out var item)) continue;
            comment.LikeCount = item.Count;
            comment.Liked = userId > 0 && item.Mine;
        }
    }

    private string InitialStatus(SiteSettings settings) =>
        settings.CommentApprovalRequired && !currentUser.HasPermission("comments:4")
            ? "pending"
            : "approved";

    private static ServiceError? ValidateContent(string content) => content.Length switch
    {
        0 => ServiceError.Validation("Comment content is required", "content", "comment_content_required"),
        > 5000 => ServiceError.Validation("Comment content is too long", "content", "comment_content_too_long"),
        _ => null
    };

    public async Task<ServiceResult<CommentDetail>> UpdateMineAsync(
        CommentEdit request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        var content = request.Content.Trim();
        if (ValidateContent(content) is { } invalid)
            return ServiceResult<CommentDetail>.Failure(invalid);
        var comment = await FindMineAsync(request.Id, userId, cancellationToken);
        if (comment == null)
            return ServiceResult<CommentDetail>.Failure(CommentNotFound);

        if (content != comment.Content)
        {
            comment.Content = content;
            comment.EditedAt = comment.UpdatedAt = DateTime.UtcNow;
            // Otherwise approved text could be replaced by anything.
            comment.Status = InitialStatus(await siteSettings.GetAsync(cancellationToken));
            await uow.SaveChangesAsync(cancellationToken);
        }
        return ServiceResult<CommentDetail>.Success(new CommentDetail { Comment = ToMessage(comment) });
    }

    public async Task<ServiceResult<DeleteCommentResult>> DeleteMineAsync(
        CommentLookup request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        var comment = await FindMineAsync(request.Id, userId, cancellationToken);
        if (comment == null)
            return ServiceResult<DeleteCommentResult>.Failure(CommentNotFound);
        comment.DeletedAt = comment.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<DeleteCommentResult>.Success(new DeleteCommentResult { Success = true });
    }

    public async Task<ServiceResult<CommentLikeResult>> SetLikeAsync(
        CommentLookup request,
        long userId,
        bool liked,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<CommentLikeResult>.Failure(ServiceError.Unauthorized());
        if (!await IsVisibleAsync(request.Id, cancellationToken))
            return ServiceResult<CommentLikeResult>.Failure(CommentNotFound);

        var existing = await uow.CommentLikes.Query().FirstOrDefaultAsync(
            like => like.CommentId == request.Id && like.UserId == userId, cancellationToken);
        if (liked && existing == null)
            await uow.CommentLikes.AddAsync(new CommentLikeEntity
            {
                CommentId = request.Id,
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            }, cancellationToken);
        else if (!liked && existing != null)
            await uow.CommentLikes.DeleteAsync(existing, cancellationToken);
        try
        {
            await uow.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A double click already did the same.
        }
        return ServiceResult<CommentLikeResult>.Success(new CommentLikeResult
        {
            Liked = liked,
            LikeCount = await uow.CommentLikes.Query().LongCountAsync(
                like => like.CommentId == request.Id, cancellationToken)
        });
    }

    public async Task<ServiceResult<PostActionResult>> ReportAsync(
        CommentReport request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<PostActionResult>.Failure(ServiceError.Unauthorized());
        var reason = request.Reason.Trim();
        if (reason.Length is 0 or > 500)
            return ServiceResult<PostActionResult>.Failure(ServiceError.Validation(
                "A reason of up to 500 characters is required", "reason", "invalid_report_reason"));
        if (!await IsVisibleAsync(request.Id, cancellationToken))
            return ServiceResult<PostActionResult>.Failure(CommentNotFound);

        var report = await uow.CommentReports.Query().FirstOrDefaultAsync(
            item => item.CommentId == request.Id && item.UserId == userId, cancellationToken);
        if (report == null)
            await uow.CommentReports.AddAsync(new CommentReportEntity
            {
                CommentId = request.Id,
                UserId = userId,
                Reason = reason,
                CreatedAt = DateTime.UtcNow
            }, cancellationToken);
        else
            report.Reason = reason;
        try
        {
            await uow.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A double click already did the same.
        }
        return ServiceResult<PostActionResult>.Success(new PostActionResult { Success = true });
    }

    private static ServiceError CommentNotFound { get; } =
        ServiceError.NotFound("Comment not found", "comment_not_found");

    private async Task<CommentEntity?> FindMineAsync(long id, long userId, CancellationToken cancellationToken) =>
        userId <= 0 ? null : await uow.Comments.Query().FirstOrDefaultAsync(
            comment => comment.Id == id && comment.UserId == userId &&
                (comment.Status == "approved" || comment.Status == "pending"), cancellationToken);

    private async Task<bool> IsVisibleAsync(long id, CancellationToken cancellationToken)
    {
        var postId = await uow.Comments.Query().Where(comment => comment.Id == id && comment.Status == "approved")
            .Select(comment => comment.PostId).FirstOrDefaultAsync(cancellationToken);
        return postId > 0 && await IsPublishedAsync(postId, DateTime.UtcNow, cancellationToken);
    }

    /// <summary>A decision by a moderator answers the reports about a comment.</summary>
    private async Task CloseReportsAsync(IReadOnlyCollection<long> commentIds, CancellationToken cancellationToken)
    {
        foreach (var report in await uow.CommentReports.Query()
                     .Where(report => commentIds.Contains(report.CommentId)).ToListAsync(cancellationToken))
            await uow.CommentReports.DeleteAsync(report, cancellationToken);
    }

    public async Task<ServiceResult<CommentCatalog>> ListAdminAsync(
        AdminCommentParams request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.Before) && !string.IsNullOrEmpty(request.After))
            return ServiceResult<CommentCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));

        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<CommentCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        var status = request.Status.Trim().ToLowerInvariant();
        if (status.Length > 0 && !AllowedStatuses.Contains(status))
            return InvalidStatus<CommentCatalog>();

        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var query = uow.Comments.Query()
            .AsNoTracking()
            .Include(comment => comment.Post)
            .Include(comment => comment.Parent)
            .AsQueryable();

        if (status.Length > 0)
            query = query.Where(comment => comment.Status == status);
        if (request.PostId > 0)
            query = query.Where(comment => comment.PostId == request.PostId);
        if (request.Reported)
            query = query.Where(comment => comment.Reports.Any());
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLower();
            query = query.Where(comment =>
                comment.Content.ToLower().Contains(search) ||
                comment.AuthorName != null && comment.AuthorName.ToLower().Contains(search) ||
                comment.AuthorEmail != null && comment.AuthorEmail.ToLower().Contains(search) ||
                comment.Post.Title.ToLower().Contains(search));
        }
        if (request.CreatedAtFrom != null)
            query = query.Where(comment => comment.CreatedAt >= request.CreatedAtFrom.ToDateTime());
        if (request.CreatedAtTo != null)
            query = query.Where(comment => comment.CreatedAt <= request.CreatedAtTo.ToDateTime());

        var totalCount = await query.LongCountAsync(cancellationToken);
        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);

        if (hasAfter)
        {
            var payload = CursorHelper.Decode<CursorPayload>(request.After!);
            var createdAt = DateTime.SpecifyKind(new DateTime(payload.CreatedAtTicks), DateTimeKind.Utc);
            query = query.Where(comment => comment.CreatedAt < createdAt ||
                comment.CreatedAt == createdAt && comment.Id < payload.LastId);
        }
        else if (hasBefore)
        {
            var payload = CursorHelper.Decode<CursorPayload>(request.Before!);
            var createdAt = DateTime.SpecifyKind(new DateTime(payload.CreatedAtTicks), DateTimeKind.Utc);
            query = query.Where(comment => comment.CreatedAt > createdAt ||
                comment.CreatedAt == createdAt && comment.Id > payload.LastId);
        }

        var comments = await query
            .OrderByDescending(comment => comment.CreatedAt)
            .ThenByDescending(comment => comment.Id)
            .Take(limit + 1)
            .ToListAsync(cancellationToken);

        string EncodeCursor(CommentEntity comment) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = comment.CreatedAt.Ticks,
            LastId = comment.Id
        });

        var result = CursorPagination.ProcessPage(
            comments,
            limit,
            hasAfter,
            hasBefore,
            EncodeCursor);
        var response = new CommentCatalog
        {
            TotalCount = totalCount,
            Before = result.BeforeCursor ?? string.Empty,
            After = result.AfterCursor ?? string.Empty
        };
        response.Comments.AddRange(result.Items.Select(ToMessage));
        var ids = result.Items.Select(comment => comment.Id).ToArray();
        var reports = (await uow.CommentReports.Query().AsNoTracking()
            .Where(report => ids.Contains(report.CommentId)).OrderBy(report => report.CreatedAt)
            .ToListAsync(cancellationToken)).ToLookup(report => report.CommentId, report => report.Reason);
        foreach (var comment in response.Comments)
        {
            comment.ReportCount = reports[comment.Id].Count();
            comment.ReportReasons.AddRange(reports[comment.Id].Distinct().Take(5));
        }
        return ServiceResult<CommentCatalog>.Success(response);
    }

    public async Task<ServiceResult<CommentCatalog>> ListMineAsync(
        MyCommentsQuery request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<CommentCatalog>.Failure(ServiceError.Unauthorized());

        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);
        var query = uow.Comments.Query().AsNoTracking()
            .Include(comment => comment.Post)
            .Where(comment => comment.UserId == userId && comment.Post!.DeletedAt == null);
        var comments = await query
            .OrderByDescending(comment => comment.CreatedAt)
            .ThenByDescending(comment => comment.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
        var response = new CommentCatalog { TotalCount = await query.LongCountAsync(cancellationToken) };
        response.Comments.AddRange(comments.Select(ToMessage));
        return ServiceResult<CommentCatalog>.Success(response);
    }

    public async Task<ServiceResult<CommentDetail>> UpdateStatusAsync(
        CommentStatusUpdate request,
        CancellationToken cancellationToken = default)
    {
        var status = request.Status.Trim().ToLowerInvariant();
        if (!AllowedStatuses.Contains(status))
            return InvalidStatus<CommentDetail>();

        var comment = await uow.Comments.Query()
            .Include(item => item.Post)
            .FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken);
        if (comment == null)
            return ServiceResult<CommentDetail>.Failure(
                ServiceError.NotFound("Comment not found", "comment_not_found"));

        comment.Status = status;
        comment.UpdatedAt = DateTime.UtcNow;
        await CloseReportsAsync([comment.Id], cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<CommentDetail>.Success(new CommentDetail
        {
            Comment = ToMessage(comment)
        });
    }

    public async Task<ServiceResult<CommentModerationResult>> UpdateStatusesAsync(
        CommentBatchStatusUpdate request,
        CancellationToken cancellationToken = default)
    {
        var status = request.Status.Trim().ToLowerInvariant();
        if (!AllowedStatuses.Contains(status))
            return InvalidStatus<CommentModerationResult>();

        var comments = await uow.Comments.Query()
            .Where(comment => request.Ids.Contains(comment.Id))
            .ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var comment in comments)
        {
            comment.Status = status;
            comment.UpdatedAt = now;
        }

        await CloseReportsAsync(comments.Select(comment => comment.Id).ToArray(), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<CommentModerationResult>.Success(new CommentModerationResult
        {
            UpdatedCount = comments.Count
        });
    }

    public async Task<ServiceResult<DeleteCommentResult>> DeleteAsync(
        CommentLookup request,
        CancellationToken cancellationToken = default)
    {
        var comment = await uow.Comments.Query()
            .FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken);
        if (comment == null)
            return ServiceResult<DeleteCommentResult>.Failure(
                ServiceError.NotFound("Comment not found", "comment_not_found"));

        comment.DeletedAt = DateTime.UtcNow;
        comment.UpdatedAt = comment.DeletedAt.Value;
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<DeleteCommentResult>.Success(new DeleteCommentResult
        {
            Success = true
        });
    }

    public async Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default)
    {
        var comments = await uow.Comments.Query()
            .Where(comment => request.Ids.Contains(comment.Id))
            .ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var comment in comments)
        {
            comment.DeletedAt = now;
            comment.UpdatedAt = now;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<BatchDeletionResult>.Success(new BatchDeletionResult
        {
            DeletedCount = comments.Count
        });
    }

    private Task<bool> IsPublishedAsync(long postId, DateTime now, CancellationToken cancellationToken) =>
        uow.Posts.Query().AsNoTracking().AnyAsync(
            post => post.Id == postId && post.Status == "published" &&
                post.PublishedAt != null && post.PublishedAt <= now,
            cancellationToken);

    // Guests read this list, and the e-mail address is only for the staff who moderate comments.
    private static CommentDto ToPublicMessage(CommentEntity comment)
    {
        // Only the place of a removed comment is shown, above the replies it received.
        if (comment.DeletedAt != null || comment.Status != "approved")
            return new CommentDto
            {
                Id = comment.Id,
                PostId = comment.PostId,
                CreatedAt = comment.CreatedAt.ToString("O"),
                IsRemoved = true
            };
        var message = ToMessage(comment);
        message.AuthorEmail = string.Empty;
        return message;
    }

    private static CommentDto ToMessage(CommentEntity comment) => new()
    {
        Id = comment.Id,
        PostId = comment.PostId,
        ParentId = comment.ParentId ?? 0,
        UserId = comment.UserId ?? 0,
        Content = comment.Content,
        Status = comment.Status,
        CreatedAt = comment.CreatedAt.ToString("O"),
        AuthorName = comment.AuthorName ?? string.Empty,
        AuthorEmail = comment.AuthorEmail ?? string.Empty,
        PostTitle = comment.Post?.Title ?? string.Empty,
        UpdatedAt = comment.UpdatedAt.ToString("O"),
        PostSlug = comment.Post?.Slug ?? string.Empty,
        ParentContent = comment.Parent?.Content ?? string.Empty,
        EditedAt = comment.EditedAt?.ToString("O") ?? string.Empty
    };

    private static ServiceResult<T> InvalidStatus<T>() => ServiceResult<T>.Failure(
        ServiceError.Validation(
            "Comment status must be pending, approved, spam, or rejected.",
            "status",
            "invalid_comment_status"));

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
