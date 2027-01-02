using Contracts.Protos.Notification;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Notification.Infrastructure.Persistence;

namespace Notification.Application.Services;

/// <summary>The bell of the signed-in person.</summary>
public sealed class UserNotificationService(NotificationDbContext db)
{
    public async Task<ServiceResult<MyNotificationCatalog>> ListAsync(
        MyNotificationQuery request, long userId, CancellationToken cancellationToken = default)
    {
        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 10, 1, 50);
        var rows = await db.UserNotifications.AsNoTracking()
            .Where(row => row.RecipientId == userId && (request.BeforeId <= 0 || row.Id < request.BeforeId))
            .Where(row => !request.UnreadOnly || row.ReadAt == null)
            .OrderByDescending(row => row.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var response = new MyNotificationCatalog
        {
            HasMore = rows.Count > limit,
            UnreadCount = await CountUnreadAsync(userId, cancellationToken)
        };
        response.Notifications.AddRange(rows.Take(limit).Select(row => new MyNotification
        {
            Id = row.Id,
            Kind = row.Kind,
            ActorName = row.ActorName,
            Title = row.Title,
            Url = row.Url,
            CreatedAt = row.CreatedAt.ToString("O"),
            IsRead = row.ReadAt != null
        }));
        return ServiceResult<MyNotificationCatalog>.Success(response);
    }

    public async Task<ServiceResult<MyNotificationsReadResult>> MarkReadAsync(
        MyNotificationsRead request, long userId, CancellationToken cancellationToken = default)
    {
        var ids = request.Ids.ToArray();
        var now = DateTime.UtcNow;
        // Not simply all of them: news may have arrived since the person looked.
        await db.UserNotifications
            .Where(row => row.RecipientId == userId && row.ReadAt == null &&
                (ids.Length > 0 ? ids.Contains(row.Id) : row.Id <= request.UpToId))
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, now), cancellationToken);
        return ServiceResult<MyNotificationsReadResult>.Success(new MyNotificationsReadResult
        {
            UnreadCount = await CountUnreadAsync(userId, cancellationToken)
        });
    }

    /// <param name="confirmedEmail">Null when the person has not shown that the address is theirs.</param>
    public async Task<ServiceResult<ForgetMeResult>> ForgetAsync(
        long userId, string? confirmedEmail, CancellationToken cancellationToken = default)
    {
        await db.UserNotifications.Where(row => row.RecipientId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.TelegramConnectTokens.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await db.TelegramSubscriptions.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(confirmedEmail))
        {
            var email = confirmedEmail.Trim().ToLowerInvariant();
            await db.NewsletterSubscriptions.Where(row => row.Email == email).ExecuteDeleteAsync(cancellationToken);
        }
        return ServiceResult<ForgetMeResult>.Success(new ForgetMeResult { Success = true });
    }

    private Task<long> CountUnreadAsync(long userId, CancellationToken cancellationToken) =>
        db.UserNotifications.LongCountAsync(row => row.RecipientId == userId && row.ReadAt == null, cancellationToken);
}
