using Contracts.Interfaces;
using Notification.Domain.Entities;

namespace Notification.Domain.Interfaces;

public interface INewsletterSubscriptionRepository : IRepository<NewsletterSubscriptionEntity>
{
    Task<NewsletterSubscriptionEntity?> GetByEmailAsync(
        string email,
        CancellationToken ct = default);
}
