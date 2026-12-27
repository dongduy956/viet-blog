using Contracts.Interfaces;
using Notification.Domain.Interfaces;

namespace Notification.Domain.Interfaces;

public interface INotificationUnitOfWork : IUnitOfWork
{
    ITelegramSubscriptionRepository TelegramSubscriptions { get; }
    ITelegramConnectTokenRepository TelegramConnectTokens { get; }
    INewsletterSubscriptionRepository NewsletterSubscriptions { get; }
}
