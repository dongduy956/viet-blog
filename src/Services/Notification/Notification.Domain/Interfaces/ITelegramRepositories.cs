using Contracts.Interfaces;
using Notification.Domain.Entities;

namespace Notification.Domain.Interfaces;

public interface ITelegramSubscriptionRepository : IRepository<TelegramSubscriptionEntity>
{
    Task<TelegramSubscriptionEntity?> GetByUserIdAsync(
        long userId,
        CancellationToken ct = default);
    Task<TelegramSubscriptionEntity?> GetByTelegramUserIdAsync(
        long telegramUserId,
        CancellationToken ct = default);
}

public interface ITelegramConnectTokenRepository : IRepository<TelegramConnectTokenEntity>
{
    Task<TelegramConnectTokenEntity?> GetAvailableByTokenHashAsync(
        string tokenHash,
        DateTime now,
        CancellationToken ct = default);
    Task<bool> MarkUsedIfAvailableAsync(
        long id,
        DateTime now,
        CancellationToken ct = default);
    Task RevokeAvailableByUserIdAsync(
        long userId,
        DateTime now,
        CancellationToken ct = default);
}
