using Contracts.Common;
using Contracts.Protos.Notification;
using Contracts.Results;
using Notification.Application.Interfaces;
using Notification.Application.Services;
using Notification.Infrastructure.Configurations;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Notification.Grpc.Services;

public class NotificationGrpcServiceImpl(
    BroadcastTrackingService tracking,
    UserNotificationService notifications,
    ITelegramApplicationService telegramService,
    INewsletterApplicationService newsletterService,
    IOptions<TelegramOptions> telegramOptions,
    ICurrentUser currentUser) : NotificationGrpcService.NotificationGrpcServiceBase
{
    private string? ConfirmedEmail => currentUser.HasClaim("email_confirmed", "true") ? currentUser.Email : null;

    public override async Task<NewsletterLinkResult> ConfirmNewsletter(
        NewsletterLink request, ServerCallContext context) =>
        (await newsletterService.ConfirmAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<NewsletterLinkResult> UnsubscribeNewsletter(
        NewsletterLink request, ServerCallContext context) =>
        (await newsletterService.UnsubscribeAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<NewsletterActionResult> UnsubscribeMyNewsletter(
        MyNewsletterQuery request, ServerCallContext context) =>
        (await newsletterService.UnsubscribeOwnAsync(ConfirmedEmail, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<MyNotificationCatalog> ListMyNotifications(
        MyNotificationQuery request, ServerCallContext context) =>
        (await notifications.ListAsync(request, currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<MyNotificationsReadResult> MarkMyNotificationsRead(
        MyNotificationsRead request, ServerCallContext context) =>
        (await notifications.MarkReadAsync(request, currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<ForgetMeResult> ForgetMe(ForgetMeCommand request, ServerCallContext context) =>
        (await notifications.ForgetAsync(currentUser.UserId, ConfirmedEmail, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<BroadcastTrackingReport> GetBroadcastTracking(
        BroadcastTrackingLookup request, ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:1"))
            return ServiceResult<BroadcastTrackingReport>.Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);
        if (!long.TryParse(request.Id, out var id) || id <= 0)
            return ServiceResult<BroadcastTrackingReport>.Failure(
                ServiceError.Validation("Invalid broadcast id.", "id", "invalid_broadcast_id"))
                .ToGrpcResponse(response => response);
        var report = await tracking.GetAsync(id, context.CancellationToken);
        return ServiceResult<BroadcastTrackingReport>.Success(report).ToGrpcResponse(response => response);
    }

    public override async Task<ConnectTokenChallenge> GenerateConnectToken(
        TelegramConnectTarget request,
        ServerCallContext context)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId <= 0)
            return ServiceResult<ConnectTokenChallenge>
                .Failure(ServiceError.Unauthorized())
                .ToGrpcResponse(response => response);

        var result = await telegramService.GenerateConnectTokenAsync(
            new TelegramConnectTarget { UserId = currentUser.UserId },
            telegramOptions.Value.BotUsername,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TelegramAccountDetail> GetTelegramAccount(
        TelegramAccountTarget request,
        ServerCallContext context)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId <= 0)
            return ServiceResult<TelegramAccountDetail>
                .Failure(ServiceError.Unauthorized())
                .ToGrpcResponse(response => response);

        var result = await telegramService.GetAccountAsync(
            new TelegramAccountTarget { UserId = currentUser.UserId },
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DisconnectTelegramResult> DisconnectTelegram(
        TelegramAccountTarget request,
        ServerCallContext context)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId <= 0)
            return ServiceResult<DisconnectTelegramResult>
                .Failure(ServiceError.Unauthorized())
                .ToGrpcResponse(response => response);

        var result = await telegramService.DisconnectAsync(
            new TelegramAccountTarget { UserId = currentUser.UserId },
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TelegramSubscriberCatalog> GetTelegramSubscriptions(
        SubscriberParams request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:1"))
            return ServiceResult<TelegramSubscriberCatalog>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await telegramService.ListAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TelegramSubscriptionActionResult> DeactivateTelegramSubscription(
        SubscriberLookup request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:4"))
            return ServiceResult<TelegramSubscriptionActionResult>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await telegramService.DeactivateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TelegramSubscriptionActionResult> DeleteTelegramSubscription(
        SubscriberLookup request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:8"))
            return ServiceResult<TelegramSubscriptionActionResult>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await telegramService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<SubscriptionBatchDeletionResult> DeleteTelegramSubscriptions(
        SubscriptionBatchDeletion request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:8"))
            return ServiceResult<SubscriptionBatchDeletionResult>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await telegramService.DeleteManyAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<NewsletterSubscriptionResult> SubscribeNewsletter(
        NewsletterSubscription request,
        ServerCallContext context)
    {
        var result = await newsletterService.SubscribeAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<MyNewsletterStatus> GetMyNewsletterSubscription(
        MyNewsletterQuery request,
        ServerCallContext context)
    {
        var result = await newsletterService.GetStatusAsync(currentUser.Email, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<SubscriberCatalog> GetNewsletterSubscriptions(
        SubscriberParams request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:1"))
            return ServiceResult<SubscriberCatalog>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await newsletterService.ListAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<NewsletterActionResult> DeactivateNewsletterSubscription(
        SubscriberLookup request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:4"))
            return ServiceResult<NewsletterActionResult>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await newsletterService.DeactivateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<NewsletterActionResult> DeleteNewsletterSubscription(
        SubscriberLookup request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:8"))
            return ServiceResult<NewsletterActionResult>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await newsletterService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<SubscriptionBatchDeletionResult> DeleteNewsletterSubscriptions(
        SubscriptionBatchDeletion request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("notifications:8"))
            return ServiceResult<SubscriptionBatchDeletionResult>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await newsletterService.DeleteManyAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}

