using Contracts.Common;
using Contracts.Protos.Jobs;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Entities;
using Reporting.Domain.Interfaces;

namespace Reporting.Application.Services;

public sealed class AdminBroadcastDashboardService(
    IReportingUnitOfWork unitOfWork,
    ICurrentUser currentUser)
{
    public async Task<ServiceResult<AdminBroadcastDashboard>> GetAsync(
        AdminBroadcastDashboardQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("notifications:1"))
            return ServiceResult<AdminBroadcastDashboard>.Failure(ServiceError.Forbidden());

        var now = DateTime.UtcNow;
        var days = Math.Clamp(request.Days > 0 ? request.Days : 30, 7, 90);
        var recentLimit = Math.Clamp(request.RecentLimit > 0 ? request.RecentLimit : 5, 3, 10);
        var periodStart = now.Date.AddDays(-(days - 1));
        var broadcasts = unitOfWork.BroadcastJobs.Query().AsNoTracking();

        var response = new AdminBroadcastDashboard
        {
            GeneratedAt = now.ToString("O"),
            Days = days,
            TotalBroadcasts = await broadcasts.LongCountAsync(cancellationToken),
            PendingBroadcasts = await broadcasts.LongCountAsync(
                item => item.Status == "pending",
                cancellationToken),
            ProcessingBroadcasts = await broadcasts.LongCountAsync(
                item => item.Status == "processing",
                cancellationToken),
            CompletedBroadcasts = await broadcasts.LongCountAsync(
                item => item.Status == "completed",
                cancellationToken),
            FailedBroadcasts = await broadcasts.LongCountAsync(
                item => item.Status == "failed",
                cancellationToken),
            ScheduledBroadcasts = await broadcasts.LongCountAsync(
                item => item.Status == "pending" && item.ScheduledAt > now,
                cancellationToken),
            TotalRecipients = await broadcasts.SumAsync(
                item => (long)item.RecipientCount,
                cancellationToken),
            DeliveredRecipients = await broadcasts.SumAsync(
                item => (long)item.Succeeded,
                cancellationToken),
            FailedRecipients = await broadcasts.SumAsync(
                item => (long)item.Failed,
                cancellationToken)
        };

        var inPeriod = broadcasts.Where(item => item.CreatedAt >= periodStart && item.CreatedAt <= now);
        var activity = await inPeriod
            .GroupBy(item => item.CreatedAt.Date)
            .Select(group => new
            {
                Date = group.Key,
                BroadcastCount = group.LongCount(),
                RecipientCount = group.Sum(item => (long)item.RecipientCount)
            })
            .ToDictionaryAsync(item => item.Date, cancellationToken);
        for (var date = periodStart; date <= now.Date; date = date.AddDays(1))
        {
            activity.TryGetValue(date, out var item);
            response.Activity.Add(new BroadcastActivityDay
            {
                Date = date.ToString("yyyy-MM-dd"),
                BroadcastCount = item?.BroadcastCount ?? 0,
                RecipientCount = item?.RecipientCount ?? 0
            });
        }

        response.BroadcastsInPeriod = activity.Values.Sum(day => day.BroadcastCount);
        response.Channels.AddRange(await GroupChannels(broadcasts).ToListAsync(cancellationToken));
        response.PeriodChannels.AddRange(await GroupChannels(inPeriod).ToListAsync(cancellationToken));

        static IQueryable<BroadcastChannelSummary> GroupChannels(IQueryable<ReportBroadcastJobEntity> jobs) => jobs
            .GroupBy(item => item.Channel)
            .Select(group => new BroadcastChannelSummary
            {
                Channel = group.Key,
                BroadcastCount = group.LongCount(),
                RecipientCount = group.Sum(item => (long)item.RecipientCount),
                Succeeded = group.Sum(item => (long)item.Succeeded),
                Failed = group.Sum(item => (long)item.Failed)
            })
            .OrderByDescending(item => item.BroadcastCount)
            .ThenBy(item => item.Channel);

        var recentBroadcasts = await broadcasts
            .OrderByDescending(item => item.CreatedAt)
            .Take(recentLimit)
            .Select(item => new
            {
                item.Id,
                item.Channel,
                item.Subject,
                item.Status,
                item.RecipientCount,
                item.Succeeded,
                item.Failed,
                item.CreatedAt,
                item.ScheduledAt
            })
            .ToListAsync(cancellationToken);
        response.RecentBroadcasts.AddRange(recentBroadcasts.Select(item =>
            new DashboardBroadcastSummary
            {
                Id = item.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Channel = item.Channel,
                Subject = item.Subject,
                Status = ToDashboardStatus(item.Status),
                RecipientCount = item.RecipientCount,
                Succeeded = item.Succeeded,
                Failed = item.Failed,
                CreatedAt = item.CreatedAt.ToString("O"),
                ScheduledAt = item.ScheduledAt?.ToString("O") ?? string.Empty
            }));

        return ServiceResult<AdminBroadcastDashboard>.Success(response);
    }

    private static string ToDashboardStatus(string status) => status switch
    {
        "pending" => "Pending",
        "processing" => "Processing",
        "completed" => "Completed",
        "failed" => "Failed",
        _ => status
    };
}
