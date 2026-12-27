using Contracts.Persistence;
using Notification.Domain.Entities;
using Notification.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Notification.Infrastructure.Persistence;

public class NewsletterSubscriptionRepository(NotificationDbContext context)
    : Repository<NewsletterSubscriptionEntity>(context), INewsletterSubscriptionRepository
{
    public Task<NewsletterSubscriptionEntity?> GetByEmailAsync(
        string email,
        CancellationToken ct = default)
        => DbSet.FirstOrDefaultAsync(
            subscription => subscription.Email == email,
            ct);
}
