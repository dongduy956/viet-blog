using Contracts.Protos.Notification;
using Contracts.Results;
using Notification.Application.Models;

namespace Notification.Application.Interfaces;

public interface ITelegramApplicationService
{
    Task<ServiceResult<ConnectTokenChallenge>> GenerateConnectTokenAsync(
        TelegramConnectTarget request,
        string botUsername,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TelegramAccountDetail>> GetAccountAsync(
        TelegramAccountTarget request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DisconnectTelegramResult>> DisconnectAsync(
        TelegramAccountTarget request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TelegramSubscriptionChange>> SubscribeAsync(
        TelegramSubscriberRegistration request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TelegramSubscriptionChange>> UnsubscribeAsync(
        long telegramUserId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TelegramSubscriberCatalog>> ListAsync(
        SubscriberParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TelegramSubscriptionActionResult>> DeactivateAsync(
        SubscriberLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TelegramSubscriptionActionResult>> DeleteAsync(
        SubscriberLookup request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SubscriptionBatchDeletionResult>> DeleteManyAsync(
        SubscriptionBatchDeletion request,
        CancellationToken cancellationToken = default);
    Task DeactivateByTelegramUserIdAsync(
        long telegramUserId,
        CancellationToken cancellationToken = default);
}

