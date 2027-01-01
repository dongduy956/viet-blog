using Contracts.Common;
using Contracts.Protos.Media;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Entities;
using Reporting.Domain.Interfaces;

namespace Reporting.Application.Services;

public sealed class MediaDashboardService(
    IReportingUnitOfWork unitOfWork,
    ICurrentUser currentUser)
{
    public async Task<ServiceResult<AdminMediaDashboard>> GetAsync(
        AdminMediaDashboardQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("media:1"))
            return ServiceResult<AdminMediaDashboard>.Failure(ServiceError.Forbidden());

        var period = new ReportPeriod(request.Days);
        var topLimit = Math.Clamp(request.TopLimit > 0 ? request.TopLimit : 5, 3, 10);
        var files = unitOfWork.MediaFiles.Query().AsNoTracking();
        var response = new AdminMediaDashboard
        {
            GeneratedAt = period.Now.ToString("O"),
            Days = period.Days,
            TotalFiles = await files.LongCountAsync(cancellationToken),
            TotalBytes = await files.SumAsync(file => (long?)file.FileSize, cancellationToken) ?? 0,
            ImageFiles = await files.LongCountAsync(
                file => file.MimeType.StartsWith("image/"),
                cancellationToken),
            DocumentFiles = await files.LongCountAsync(
                file => file.MimeType == "application/pdf" ||
                    file.MimeType.StartsWith("text/") ||
                    file.MimeType.Contains("document") ||
                    file.MimeType.Contains("sheet"),
                cancellationToken),
            VideoFiles = await files.LongCountAsync(
                file => file.MimeType.StartsWith("video/"),
                cancellationToken),
            FilesInPeriod = await files.LongCountAsync(
                file => file.CreatedAt >= period.Start,
                cancellationToken),
            BytesInPeriod = await files
                .Where(file => file.CreatedAt >= period.Start)
                .SumAsync(file => (long?)file.FileSize, cancellationToken) ?? 0,
            ImagesMissingAltText = await files.LongCountAsync(
                file => file.MimeType.StartsWith("image/") &&
                    (file.AltText == null || file.AltText == string.Empty),
                cancellationToken)
        };
        response.OtherFiles = response.TotalFiles - response.ImageFiles -
            response.DocumentFiles - response.VideoFiles;

        var previous = files.Where(file => file.CreatedAt >= period.PreviousStart && file.CreatedAt < period.Start);
        response.PreviousTotals = new MediaActivityDay
        {
            FileCount = await previous.LongCountAsync(cancellationToken),
            ByteCount = await previous.SumAsync(file => (long?)file.FileSize, cancellationToken) ?? 0
        };

        var activity = await files
            .Where(file => file.CreatedAt >= period.Start && file.CreatedAt <= period.Now)
            .GroupBy(file => file.CreatedAt.AddHours(ReportPeriod.OffsetHours).Date)
            .Select(group => new
            {
                Date = group.Key,
                FileCount = group.LongCount(),
                ByteCount = group.Sum(file => file.FileSize)
            })
            .ToDictionaryAsync(item => item.Date, cancellationToken);
        foreach (var date in period.Dates)
        {
            activity.TryGetValue(date, out var item);
            response.Activity.Add(new MediaActivityDay
            {
                Date = date.ToString("yyyy-MM-dd"),
                FileCount = item?.FileCount ?? 0,
                ByteCount = item?.ByteCount ?? 0
            });
        }

        var mimeTypes = await files
            .GroupBy(file => file.MimeType)
            .Select(group => new
            {
                MimeType = group.Key,
                FileCount = group.LongCount(),
                ByteCount = group.Sum(file => file.FileSize)
            })
            .OrderByDescending(item => item.FileCount)
            .ThenByDescending(item => item.ByteCount)
            .Take(topLimit)
            .ToListAsync(cancellationToken);
        response.TopMimeTypes.AddRange(mimeTypes.Select(item => new MimeTypeSummary
        {
            MimeType = item.MimeType,
            FileCount = item.FileCount,
            ByteCount = item.ByteCount
        }));

        return ServiceResult<AdminMediaDashboard>.Success(response);
    }
}
