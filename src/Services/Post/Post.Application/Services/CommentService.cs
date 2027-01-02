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
        if (content.Length == 0)
            return ServiceResult<CreatedComment>.Failure(
                ServiceError.Validation("Comment content is required", "content", "comment_content_required"));
        if (content.Length > 5000)
            return ServiceResult<CreatedComment>.Failure(
                ServiceError.Validation("Comment content is too long", "content", "comment_content_too_long"));

        var settings = await siteSettings.GetAsync(cancellationToken);
        if (!settings.CommentsEnabled)
            return ServiceResult<CreatedComment>.Failure(
                ServiceError.Forbidden("Comments are currently closed", "comments_disabled"));

        var now = DateTime.UtcNow;
        if (!await IsPublishedAsync(request.PostId, now, cancellationToken))
            return ServiceResult<CreatedComment>.Failure(
                ServiceError.NotFound("Published post not found", "post_not_found"));

        if (request.ParentId > 0)
        {
            var validParent = await uow.Comments.Query().AsNoTracking().AnyAsync(
                comment => comment.Id == request.ParentId && comment.PostId == request.PostId,
                cancellationToken);
            if (!validParent)
                return ServiceResult<CreatedComment>.Failure(
                    ServiceError.NotFound("Parent comment not found", "parent_comment_not_found"));
        }

        var entity = new CommentEntity
        {
            PostId = request.PostId,
            ParentId = request.ParentId > 0 ? request.ParentId : null,
            UserId = userId,
            AuthorName = currentUser is { IsAuthenticated: true } && currentUser.UserId == userId
                ? currentUser.DisplayName : null,
            AuthorEmail = currentUser is { IsAuthenticated: true } && currentUser.UserId == userId
                ? currentUser.Email : null,
            Content = content,
            Status = settings.CommentApprovalRequired && !currentUser.HasPermission("comments:4") ? "pending" : "approved",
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
            request.PostId, request.Before, request.After, limit, request.NewestFirst, cancellationToken);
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
        return ServiceResult<CommentCatalog>.Success(response);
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
        ParentContent = comment.Parent?.Content ?? string.Empty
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
