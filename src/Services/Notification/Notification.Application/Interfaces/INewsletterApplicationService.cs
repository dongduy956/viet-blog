using Contracts.Protos.Notification;
using Contracts.Results;

namespace Notification.Application.Interfaces;

public interface INewsletterApplicationService
{
    Task<ServiceResult<NewsletterSubscriptionResult>> SubscribeAsync(
        NewsletterSubscription request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<MyNewsletterStatus>> GetStatusAsync(
        string? email,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SubscriberCatalog>> ListAsync(
        SubscriberParams request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<NewsletterActionResult>> DeactivateAsync(
        SubscriberLookup request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<NewsletterActionResult>> DeleteAsync(
        SubscriberLookup request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SubscriptionBatchDeletionResult>> DeleteManyAsync(
        SubscriptionBatchDeletion request,
        CancellationToken cancellationToken = default);
}

