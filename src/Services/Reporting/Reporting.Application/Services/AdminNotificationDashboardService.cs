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

        var period = new ReportPeriod(request.Days);
        var newsletter = unitOfWork.NewsletterSubscriptions.Query().AsNoTracking();
        var telegram = unitOfWork.TelegramSubscriptions.Query().AsNoTracking();

        var response = new AdminNotificationDashboard
        {
            GeneratedAt = period.Now.ToString("O"),
            Days = period.Days,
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

        var newsletterStarts = await CountByDayAsync(newsletter.Select(item => item.SubscribedAt));
        var telegramStarts = await CountByDayAsync(telegram.Select(item => item.SubscribedAt));
        var newsletterStops = await CountByDayAsync(newsletter
            .Where(item => !item.IsActive && item.UnsubscribedAt != null).Select(item => item.UnsubscribedAt!.Value));
        var telegramStops = await CountByDayAsync(telegram
            .Where(item => !item.IsActive && item.UnsubscribedAt != null).Select(item => item.UnsubscribedAt!.Value));

        // Both periods are read together, so each dictionary also holds the days before the first date.
        Task<Dictionary<DateTime, long>> CountByDayAsync(IQueryable<DateTime> moments) => moments
            .Where(moment => moment >= period.PreviousStart && moment <= period.Now)
            .GroupBy(moment => moment.AddHours(ReportPeriod.OffsetHours).Date)
            .Select(group => new { Date = group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(item => item.Date, item => item.Count, cancellationToken);

        var firstDate = period.Dates.First();
        long Previous(Dictionary<DateTime, long> counts) => counts.Where(day => day.Key < firstDate).Sum(day => day.Value);

        response.NewsletterSubscribersInPeriod = newsletterStarts.Values.Sum() - Previous(newsletterStarts);
        response.TelegramSubscribersInPeriod = telegramStarts.Values.Sum() - Previous(telegramStarts);
        response.PreviousTotals = new NotificationActivityDay
        {
            NewsletterSubscriptions = Previous(newsletterStarts),
            TelegramSubscriptions = Previous(telegramStarts),
            NewsletterUnsubscriptions = Previous(newsletterStops),
            TelegramUnsubscriptions = Previous(telegramStops)
        };

        foreach (var date in period.Dates)
        {
            response.Activity.Add(new NotificationActivityDay
            {
                Date = date.ToString("yyyy-MM-dd"),
                NewsletterSubscriptions = newsletterStarts.GetValueOrDefault(date),
                TelegramSubscriptions = telegramStarts.GetValueOrDefault(date),
                NewsletterUnsubscriptions = newsletterStops.GetValueOrDefault(date),
                TelegramUnsubscriptions = telegramStops.GetValueOrDefault(date)
            });
        }

        return ServiceResult<AdminNotificationDashboard>.Success(response);
    }
}
