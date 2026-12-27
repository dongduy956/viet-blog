using Contracts.Common;
using Contracts.Protos.Notification;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Entities;
using Reporting.Domain.Interfaces;

namespace Reporting.Application.Services;

public sealed class AdminNotificationDashboardService(
    IReportingUnitOfWork unitOfWork,
    ICurrentUser currentUser)
{
    public async Task<ServiceResult<AdminNotificationDashboard>> GetAsync(
        AdminNotificationDashboardQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("notifications:1"))
            return ServiceResult<AdminNotificationDashboard>.Failure(ServiceError.Forbidden());

        var now = DateTime.UtcNow;
        var days = Math.Clamp(request.Days > 0 ? request.Days : 30, 7, 90);
        var periodStart = now.Date.AddDays(-(days - 1));
        var newsletter = unitOfWork.NewsletterSubscriptions.Query().AsNoTracking();
        var telegram = unitOfWork.TelegramSubscriptions.Query().AsNoTracking();

        var response = new AdminNotificationDashboard
        {
            GeneratedAt = now.ToString("O"),
            Days = days,
            TotalNewsletterSubscribers = await newsletter.LongCountAsync(cancellationToken),
            ActiveNewsletterSubscribers = await newsletter.LongCountAsync(
                subscription => subscription.IsActive,
                cancellationToken),
            TotalTelegramSubscribers = await telegram.LongCountAsync(cancellationToken),
            ActiveTelegramSubscribers = await telegram.LongCountAsync(
                subscription => subscription.IsActive,
                cancellationToken),
            LinkedTelegramSubscribers = await telegram.LongCountAsync(
                subscription => subscription.UserId != null,
                cancellationToken)
        };
        response.ActiveAudience = response.ActiveNewsletterSubscribers +
            response.ActiveTelegramSubscribers;

        var newsletterActivity = await newsletter
            .Where(subscription =>
                subscription.SubscribedAt >= periodStart &&
                subscription.SubscribedAt <= now)
            .GroupBy(subscription => subscription.SubscribedAt.Date)
            .Select(group => new { Date = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);
        var telegramActivity = await telegram
            .Where(subscription =>
                subscription.SubscribedAt >= periodStart &&
                subscription.SubscribedAt <= now)
            .GroupBy(subscription => subscription.SubscribedAt.Date)
            .Select(group => new { Date = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);

        response.NewsletterSubscribersInPeriod = newsletterActivity.Values.Sum();
        response.TelegramSubscribersInPeriod = telegramActivity.Values.Sum();
        var newsletterStops = await newsletter
            .Where(item => !item.IsActive && item.UnsubscribedAt >= periodStart && item.UnsubscribedAt <= now)
            .GroupBy(item => item.UnsubscribedAt!.Value.Date)
            .Select(group => new { Date = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);
        var telegramStops = await telegram
            .Where(item => !item.IsActive && item.UnsubscribedAt >= periodStart && item.UnsubscribedAt <= now)
            .GroupBy(item => item.UnsubscribedAt!.Value.Date)
            .Select(group => new { Date = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);

        for (var date = periodStart; date <= now.Date; date = date.AddDays(1))
        {
            response.Activity.Add(new NotificationActivityDay
            {
                Date = date.ToString("yyyy-MM-dd"),
                NewsletterSubscriptions = newsletterActivity.GetValueOrDefault(date),
                TelegramSubscriptions = telegramActivity.GetValueOrDefault(date),
                NewsletterUnsubscriptions = newsletterStops.GetValueOrDefault(date),
                TelegramUnsubscriptions = telegramStops.GetValueOrDefault(date)
            });
        }

        return ServiceResult<AdminNotificationDashboard>.Success(response);
    }
}
