namespace Contracts.Events;

public interface IReaderNotificationPublisher
{
    Task PublishAsync(UserNotificationEvent notification, CancellationToken cancellationToken = default);
}

public static class UserNotificationTopics
{
    public const string Notification = "event_user_notification";
}

public static class UserNotificationKinds
{
    public const string CommentReply = "comment_reply";
    public const string PostComment = "post_comment";
    public const string FollowedPost = "followed_post";
    public const string CommentLike = "comment_like";
    public const string NewFollower = "new_follower";
}

/// <param name="EventId">The same for every attempt to send it, so that nobody is told twice.</param>
/// <param name="Url">A path on the site, starting with a slash.</param>
public sealed record UserNotificationEvent(
    string EventId,
    string Kind,
    IReadOnlyList<long> RecipientIds,
    string ActorName,
    string Title,
    string Url,
    DateTime CreatedAtUtc);
