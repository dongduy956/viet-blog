using System.Globalization;
using System.Linq.Expressions;
using Contracts.Common;
using Contracts.Protos.Reporting;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Interfaces;

namespace Reporting.Application.Services;

public sealed class ShortLinkDashboardService(IReportingUnitOfWork unitOfWork, ICurrentUser currentUser)
{
    public async Task<ServiceResult<AdminShortLinkDashboard>> GetAsync(
        AdminShortLinkDashboardQuery request, CancellationToken token = default)
    {
        if (!currentUser.HasPermission("short_links:1"))
            return ServiceResult<AdminShortLinkDashboard>.Failure(ServiceError.Forbidden("Permission short_links:1 is required."));

        var period = new ReportPeriod(request.Days);
        var limit = Math.Clamp(request.TopLimit > 0 ? request.TopLimit : 10, 1, 50);
        var links = unitOfWork.ShortLinks.Query().AsNoTracking();
        var totals = await links.GroupBy(_ => 1).Select(g => new
        {
            Total = g.LongCount(),
            Disabled = g.LongCount(x => !x.IsActive),
            Expired = g.LongCount(x => x.IsActive && x.ExpiresAt <= period.Now),
            Shared = g.LongCount(x => x.IsShared),
            Protected = g.LongCount(x => x.HasPassword)
        }).SingleOrDefaultAsync(token);
        var result = new AdminShortLinkDashboard
        {
            TotalLinks = totals?.Total ?? 0, DisabledLinks = totals?.Disabled ?? 0,
            ExpiredLinks = totals?.Expired ?? 0, SharedLinks = totals?.Shared ?? 0,
            ProtectedLinks = totals?.Protected ?? 0, PreviousTotals = new ShortLinkActivityDay()
        };
        result.ActiveLinks = result.TotalLinks - result.DisabledLinks - result.ExpiredLinks;

        // An inner join removes counters for deleted links even when their tombstones arrive out of order.
        var clicks = unitOfWork.ShortLinkClicks.Query().AsNoTracking()
            .Where(x => x.DayStartUtc >= period.PreviousStart && x.DayStartUtc <= period.Now)
            .Join(links, x => x.LinkId, l => l.Id, (x, l) => new Counter
            {
                Id = l.Id, Code = l.Code, Day = x.DayStartUtc, Count = x.Clicks,
                Device = x.Device, Source = x.Source, Target = l.TargetType, Campaign = l.UtmCampaign
            });
        var created = await links.Where(l => l.CreatedAt >= period.PreviousStart && l.CreatedAt <= period.Now)
            .GroupBy(l => l.CreatedAt.AddHours(ReportPeriod.OffsetHours).Date)
            .Select(g => new { Day = g.Key, Count = g.LongCount() }).ToDictionaryAsync(x => x.Day, x => x.Count, token);
        var opened = await clicks.GroupBy(x => x.Day.AddHours(ReportPeriod.OffsetHours).Date)
            .Select(g => new { Day = g.Key, Count = g.Sum(x => x.Count) }).ToDictionaryAsync(x => x.Day, x => x.Count, token);
        foreach (var day in period.Dates)
        {
            var previous = day.AddDays(-period.Days);
            result.PreviousTotals.Created += created.GetValueOrDefault(previous);
            result.PreviousTotals.Opens += opened.GetValueOrDefault(previous);
            result.Activity.Add(new ShortLinkActivityDay
            {
                Date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Created = created.GetValueOrDefault(day), Opens = opened.GetValueOrDefault(day)
            });
        }
        result.CreatedInPeriod = result.Activity.Sum(x => x.Created);
        result.OpensInPeriod = result.Activity.Sum(x => x.Opens);
        var current = clicks.Where(x => x.Day >= period.Start);
        var top = await current.GroupBy(x => new { x.Id, x.Code })
            .Select(g => new { g.Key.Id, g.Key.Code, Opens = g.Sum(x => x.Count) })
            .OrderByDescending(x => x.Opens).ThenBy(x => x.Id).Take(limit).ToListAsync(token);
        result.TopLinks.AddRange(top.Select(x => new MetricReportRow { Key = x.Id.ToString(), Label = "/s/" + x.Code, Value = x.Opens }));
        result.Sources.AddRange(await Groups(x => x.Source));
        result.Devices.AddRange(await Groups(x => x.Device));
        result.TargetTypes.AddRange(await Groups(x => x.Target));
        result.Campaigns.AddRange(await Groups(x => x.Campaign, limit));
        return ServiceResult<AdminShortLinkDashboard>.Success(result);

        async Task<IEnumerable<MetricReportRow>> Groups(Expression<Func<Counter, string>> field, int max = 100)
        {
            var rows = await current.GroupBy(field).Select(g => new { g.Key, Opens = g.Sum(x => x.Count) })
                .OrderByDescending(x => x.Opens).ThenBy(x => x.Key).Take(max).ToListAsync(token);
            return rows.Select(x => new MetricReportRow { Key = x.Key, Label = x.Key, Value = x.Opens });
        }
    }

    private sealed class Counter
    {
        public long Id { get; init; }
        public long Count { get; init; }
        public DateTime Day { get; init; }
        public required string Code { get; init; }
        public required string Device { get; init; }
        public required string Source { get; init; }
        public required string Target { get; init; }
        public required string Campaign { get; init; }
    }
}
