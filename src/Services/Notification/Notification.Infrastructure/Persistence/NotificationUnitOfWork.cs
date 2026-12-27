using Contracts.Persistence;
using Notification.Domain.Interfaces;

namespace Notification.Infrastructure.Persistence;

public class NotificationUnitOfWork : UnitOfWork<NotificationDbContext>, INotificationUnitOfWork
{
    public NotificationUnitOfWork(
        NotificationDbContext context,
        ITelegramSubscriptionRepository telegramSubscriptions,
        ITelegramConnectTokenRepository telegramConnectTokens,
        INewsletterSubscriptionRepository newsletterSubscriptions)
        : base(context)
    {
        TelegramSubscriptions = telegramSubscriptions;
        TelegramConnectTokens = telegramConnectTokens;
        NewsletterSubscriptions = newsletterSubscriptions;
    }

    public ITelegramSubscriptionRepository TelegramSubscriptions { get; }
    public ITelegramConnectTokenRepository TelegramConnectTokens { get; }
    public INewsletterSubscriptionRepository NewsletterSubscriptions { get; }
}
