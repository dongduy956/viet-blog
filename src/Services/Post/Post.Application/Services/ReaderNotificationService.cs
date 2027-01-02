using Contracts.Common;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Post.Domain.Interfaces;

namespace Post.Application.Services;

/// <summary>
/// Tells readers about new comments and posts. What was not sent yet is marked in the database, so a scheduled post
/// is announced when its time comes and nothing is lost while Kafka or Auth is down.
/// </summary>
public sealed class ReaderNotificationService(
    IPostUnitOfWork uow,
    IExportRelationResolver relations,
    IFollowerDirectory followers,
    IReaderNotificationPublisher publisher) : IReaderNotificationSource
{
    private const int BatchSize = 50;
    // Older news is not news, for example after an import.
    private static readonly TimeSpan Window = TimeSpan.FromDays(7);

    public async Task SendDueAsync(CancellationToken cancellationToken = default)
    {
        await SendCommentsAsync(cancellationToken);
        await SendLikesAsync(cancellationToken);
        await SendPostsAsync(cancellationToken);
    }

    private async Task SendCommentsAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var since = now - Window;
        var comments = await uow.Comments.Query().Include(comment => comment.Post).Include(comment => comment.Parent)
            .Where(comment => comment.Status == "approved" && comment.NotifiedAt == null && comment.CreatedAt > since &&
                comment.Post.Status == "published" && comment.Post.PublishedAt <= now)
            .OrderBy(comment => comment.CreatedAt).Take(BatchSize).ToListAsync(cancellationToken);
        if (comments.Count == 0) return;
        var targets = comments.Where(row => row.ReplyToId.HasValue).Select(row => row.ReplyToId!.Value).ToArray();
        var recipients = await uow.Comments.Query()
            .Where(row => targets.Contains(row.Id) && row.Status == "approved")
            .ToDictionaryAsync(row => row.Id, row => row.UserId, cancellationToken);
        foreach (var comment in comments)
        {
            if (comment.Post != null)
            {
                var url = $"/posts/{comment.Post.Slug}#comment-{comment.Id}";
                var repliedTo = comment.ReplyToId is long target
                    ? recipients.GetValueOrDefault(target)
                    : comment.Parent?.Status == "approved" ? comment.Parent.UserId : null;
                if (repliedTo > 0 && repliedTo != comment.UserId)
                    await publisher.PublishAsync(new UserNotificationEvent(
                        $"comment-{comment.Id}-reply", UserNotificationKinds.CommentReply, [repliedTo.Value],
                        comment.AuthorName ?? string.Empty, comment.Post.Title, url, comment.CreatedAt), cancellationToken);
                if (comment.Post.AuthorId != comment.UserId && comment.Post.AuthorId != repliedTo)
                    await publisher.PublishAsync(new UserNotificationEvent(
                        $"comment-{comment.Id}-post", UserNotificationKinds.PostComment, [comment.Post.AuthorId],
                        comment.AuthorName ?? string.Empty, comment.Post.Title, url, comment.CreatedAt), cancellationToken);
            }
            comment.NotifiedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SendLikesAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var since = now - Window;
        var likes = await uow.CommentLikes.Query().AsNoTracking()
            .Where(like => like.NotifiedAt == null && like.CreatedAt > since &&
                like.Comment.Status == "approved" && like.Comment.UserId > 0 && like.Comment.UserId != like.UserId &&
                like.Comment.Post.Status == "published" && like.Comment.Post.PublishedAt <= now)
            .OrderBy(like => like.CreatedAt).Take(BatchSize)
            .Select(like => new
            {
                like.CommentId, like.UserId, like.CreatedAt, Recipient = like.Comment.UserId!.Value,
                like.Comment.Post.Title, like.Comment.Post.Slug
            }).ToListAsync(cancellationToken);
        foreach (var like in likes)
        {
            // Keep likes anonymous, as in the public discussion.
            await publisher.PublishAsync(new UserNotificationEvent(
                $"like-{like.CommentId}-{like.UserId}", UserNotificationKinds.CommentLike, [like.Recipient],
                string.Empty, like.Title, $"/posts/{like.Slug}#comment-{like.CommentId}", like.CreatedAt), cancellationToken);
            await uow.CommentLikes.Query()
                .Where(row => row.CommentId == like.CommentId && row.UserId == like.UserId &&
                    row.CreatedAt == like.CreatedAt && row.NotifiedAt == null)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.NotifiedAt, DateTime.UtcNow), cancellationToken);
        }
    }

    private async Task SendPostsAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var since = now - Window;
        var posts = await uow.Posts.Query()
            .Where(post => post.Status == "published" && post.NotifiedAt == null &&
                post.PublishedAt <= now && post.PublishedAt > since)
            .OrderBy(post => post.PublishedAt).Take(BatchSize).ToListAsync(cancellationToken);
        foreach (var post in posts)
        {
            var names = await relations.GetUserNamesAsync([post.AuthorId], cancellationToken);
            await foreach (var ids in followers.GetFollowerIdsAsync(post.AuthorId, cancellationToken))
                await publisher.PublishAsync(new UserNotificationEvent(
                    $"post-{post.Id}", UserNotificationKinds.FollowedPost, ids,
                    names.GetValueOrDefault(post.AuthorId) ?? string.Empty, post.Title, $"/posts/{post.Slug}",
                    post.PublishedAt!.Value), cancellationToken);
            post.NotifiedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(cancellationToken);
        }
    }
}
