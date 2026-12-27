using Contracts.Persistence;
using Notification.Domain.Entities;
using Notification.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Notification.Infrastructure.Persistence;

public class TelegramSubscriptionRepository(NotificationDbContext context)
    : Repository<TelegramSubscriptionEntity>(context), ITelegramSubscriptionRepository
{
    public Task<TelegramSubscriptionEntity?> GetByUserIdAsync(
        long userId,
        CancellationToken ct = default) =>
        DbSet.FirstOrDefaultAsync(subscription => subscription.UserId == userId, ct);

    public Task<TelegramSubscriptionEntity?> GetByTelegramUserIdAsync(
        long telegramUserId,
        CancellationToken ct = default) =>
        DbSet.FirstOrDefaultAsync(subscription => subscription.TelegramUserId == telegramUserId, ct);
}

public class TelegramConnectTokenRepository(NotificationDbContext context)
    : Repository<TelegramConnectTokenEntity>(context), ITelegramConnectTokenRepository
{
    public Task<TelegramConnectTokenEntity?> GetAvailableByTokenHashAsync(
        string tokenHash,
        DateTime now,
        CancellationToken ct = default) =>
        DbSet.AsNoTracking().FirstOrDefaultAsync(token =>
            token.TokenHash == tokenHash &&
            token.UsedAt == null &&
            token.ExpiresAt >= now,
            ct);

    public async Task<bool> MarkUsedIfAvailableAsync(
        long id,
        DateTime now,
        CancellationToken ct = default) =>
        await DbSet.Where(token =>
                token.Id == id &&
                token.UsedAt == null &&
                token.ExpiresAt >= now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.UsedAt, now),
                ct) == 1;

    public async Task RevokeAvailableByUserIdAsync(
        long userId,
        DateTime now,
        CancellationToken ct = default) =>
        await DbSet.Where(token => token.UserId == userId && token.UsedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.UsedAt, now),
                ct);
}
