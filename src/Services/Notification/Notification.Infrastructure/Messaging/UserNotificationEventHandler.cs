using System.Text.Json;
using Contracts.Events;
using KafkaFlow;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Notification.Infrastructure.Persistence;

namespace Notification.Infrastructure.Messaging;

public sealed class UserNotificationEventHandler(IServiceScopeFactory scopes) : IMessageHandler<byte[]>
{
    public Task Handle(IMessageContext context, byte[] message) => StoreAsync(
        JsonSerializer.Deserialize<UserNotificationEvent>(message)
        ?? throw new InvalidOperationException("Invalid user notification payload."));

    public async Task StoreAsync(UserNotificationEvent item, CancellationToken cancellationToken = default)
    {
        var recipients = item.RecipientIds.Where(id => id > 0).Distinct().ToArray();
        if (recipients.Length == 0) return;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO user_notifications (recipient_id, event_id, kind, actor_name, title, url, created_at)
            SELECT recipient_id, {item.EventId}, {item.Kind}, {Cut(item.ActorName, 150)}, {Cut(item.Title, 255)},
                {Cut(item.Url, 500)}, {item.CreatedAtUtc}
            FROM unnest({recipients}) recipient_id
            ON CONFLICT (recipient_id, event_id) DO NOTHING
            """, cancellationToken);
        var expired = DateTime.UtcNow.AddDays(-180);
        await db.UserNotifications.Where(row => recipients.Contains(row.RecipientId) && row.CreatedAt < expired)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private static string Cut(string value, int length) => value.Length <= length ? value : value[..length];
}
