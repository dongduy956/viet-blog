using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;

namespace Auth.Application.Services;

public sealed class FollowerNotificationService(
    IAuthUnitOfWork uow,
    IReaderNotificationPublisher publisher) : IReaderNotificationSource
{
    public async Task SendDueAsync(CancellationToken cancellationToken = default)
    {
        var since = DateTime.UtcNow.AddDays(-7);
        var follows = await uow.UserFollows.Query().AsNoTracking()
            .Where(row => row.NotifiedAt == null && row.CreatedAt > since &&
                row.FollowerId != row.FollowingId && row.Follower.IsActive && row.Following.IsActive)
            .OrderBy(row => row.CreatedAt).Take(50)
            .Select(row => new { row.FollowerId, row.FollowingId, row.CreatedAt, row.Follower.DisplayName })
            .ToListAsync(cancellationToken);
        foreach (var follow in follows)
        {
            // The same pair cannot repeatedly ring the bell by toggling follow.
            await publisher.PublishAsync(new UserNotificationEvent(
                $"follow-{follow.FollowerId}-{follow.FollowingId}", UserNotificationKinds.NewFollower,
                [follow.FollowingId], follow.DisplayName, string.Empty, $"/authors/{follow.FollowerId}",
                follow.CreatedAt), cancellationToken);
            await uow.UserFollows.Query()
                .Where(row => row.FollowerId == follow.FollowerId && row.FollowingId == follow.FollowingId &&
                    row.CreatedAt == follow.CreatedAt && row.NotifiedAt == null)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.NotifiedAt, DateTime.UtcNow), cancellationToken);
        }
    }
}
