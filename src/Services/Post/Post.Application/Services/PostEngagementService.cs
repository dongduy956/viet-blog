using Contracts.Protos.Post;
using Contracts.Results;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Post.Application.Services;

public class PostEngagementService(IPostUnitOfWork uow, IPostService postService) : IPostEngagementService
{
    public async Task<ServiceResult<PostActionResult>> SaveAsync(
        PostTarget request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<PostActionResult>.Failure(ServiceError.Unauthorized());
        if (!await IsPublishedPostAsync(request.Id, cancellationToken))
            return ServiceResult<PostActionResult>.Failure(
                ServiceError.NotFound("Published post not found", "post_not_found"));

        var existing = await uow.SavedPosts.Query()
            .FirstOrDefaultAsync(item => item.UserId == userId && item.PostId == request.Id, cancellationToken);
        if (existing != null)
            return ServiceResult<PostActionResult>.Success(
                new PostActionResult { Success = true });

        await uow.SavedPosts.AddAsync(new SavedPostEntity
        {
            UserId = userId,
            PostId = request.Id,
            SavedAt = DateTime.UtcNow
        }, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<PostActionResult>.Success(
            new PostActionResult { Success = true });
    }

    public async Task<ServiceResult<PostActionResult>> UnsaveAsync(
        PostTarget request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<PostActionResult>.Failure(ServiceError.Unauthorized());
        var existing = await uow.SavedPosts.Query()
            .FirstOrDefaultAsync(item => item.UserId == userId && item.PostId == request.Id, cancellationToken);
        if (existing == null)
            return ServiceResult<PostActionResult>.Success(
                new PostActionResult { Success = true });

        await uow.SavedPosts.DeleteAsync(existing, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<PostActionResult>.Success(
            new PostActionResult { Success = true });
    }

    public async Task<ServiceResult<PostActionResult>> ForgetAsync(
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<PostActionResult>.Failure(ServiceError.Unauthorized());

        await uow.SavedPosts.Query().Where(saved => saved.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await uow.CommentLikes.Query().Where(like => like.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await uow.CommentReports.Query().Where(report => report.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        // The views still count for the posts.
        await uow.PostViews.Query().Where(view => view.ViewerId == userId).ExecuteUpdateAsync(
            setters => setters.SetProperty(view => view.ViewerId, (long?)null)
                .SetProperty(view => view.IpAddress, (string?)null)
                .SetProperty(view => view.UserAgent, (string?)null), cancellationToken);
        await uow.Comments.Query().IgnoreQueryFilters().Where(comment => comment.UserId == userId).ExecuteUpdateAsync(
            setters => setters.SetProperty(comment => comment.UserId, (long?)null)
                .SetProperty(comment => comment.AuthorName, (string?)null)
                .SetProperty(comment => comment.AuthorEmail, (string?)null)
                .SetProperty(comment => comment.IpAddress, (string?)null)
                .SetProperty(comment => comment.UserAgent, (string?)null), cancellationToken);
        return ServiceResult<PostActionResult>.Success(new PostActionResult { Success = true });
    }

    public async Task<ServiceResult<SavedPostIds>> GetSavedPostIdsAsync(
        SavedPostIdsQuery request,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
            return ServiceResult<SavedPostIds>.Failure(ServiceError.Unauthorized());
        var now = DateTime.UtcNow;
        var ids = await uow.SavedPosts.Query()
            .AsNoTracking()
            .Where(item => item.UserId == userId && item.Post.Status == "published" &&
                item.Post.PublishedAt != null && item.Post.PublishedAt <= now)
            .OrderByDescending(item => item.SavedAt)
            .Select(item => item.PostId)
            .ToListAsync(cancellationToken);
        var response = new SavedPostIds();
        response.PostIds.AddRange(ids);
        return ServiceResult<SavedPostIds>.Success(response);
    }

    public Task<ServiceResult<PostCatalog>> ListSavedAsync(
        UserPostParams request,
        long userId,
        CancellationToken cancellationToken = default) =>
        ListUserPostsAsync(userId, request, saved: true, cancellationToken);

    public async Task<ServiceResult<PostActionResult>> RecordViewAsync(
        PostTarget request,
        long? userId,
        string? ipAddress,
        string? userAgent,
        string? referrer,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var post = await uow.Posts.Query().FirstOrDefaultAsync(
            item => item.Id == request.Id && item.Status == "published" &&
                item.PublishedAt != null && item.PublishedAt <= now,
            cancellationToken);
        if (post == null)
            return ServiceResult<PostActionResult>.Failure(
                ServiceError.NotFound("Published post not found", "post_not_found"));

        await uow.PostViews.AddAsync(new PostViewEntity
        {
            PostId = request.Id,
            ViewerId = userId is > 0 ? userId : null,
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress,
            UserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : userAgent,
            Referrer = string.IsNullOrWhiteSpace(referrer) ? null : referrer,
            ViewedAt = now
        }, cancellationToken);
        post.ViewCount++;
        post.UpdatedAt = now;
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<PostActionResult>.Success(
            new PostActionResult { Success = true });
    }

    public Task<ServiceResult<PostCatalog>> ListHistoryAsync(
        UserPostParams request,
        long userId,
        CancellationToken cancellationToken = default) =>
        ListUserPostsAsync(userId, request, saved: false, cancellationToken);

    private Task<ServiceResult<PostCatalog>> ListUserPostsAsync(
        long userId,
        UserPostParams request,
        bool saved,
        CancellationToken cancellationToken)
    {
        if (userId <= 0)
            return Task.FromResult(ServiceResult<PostCatalog>.Failure(ServiceError.Unauthorized()));
        var listRequest = new PublicPostParams
        {
            Before = request.Before,
            After = request.After,
            Limit = request.Limit,
            CategorySlug = request.CategorySlug
        };
        return postService.ListPublicAsync(
            listRequest,
            saved ? userId : null,
            saved ? null : userId,
            cancellationToken);
    }

    private Task<bool> IsPublishedPostAsync(long postId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return uow.Posts.Query().AsNoTracking().AnyAsync(
            post => post.Id == postId && post.Status == "published" &&
                post.PublishedAt != null && post.PublishedAt <= now,
            cancellationToken);
    }
}
