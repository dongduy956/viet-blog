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

        var now = DateTime.UtcNow;
        var days = Math.Clamp(request.Days > 0 ? request.Days : 30, 7, 90);
        var topLimit = Math.Clamp(request.TopLimit > 0 ? request.TopLimit : 5, 3, 10);
        var periodStart = now.Date.AddDays(-(days - 1));
        var files = unitOfWork.MediaFiles.Query().AsNoTracking();
        var response = new AdminMediaDashboard
        {
            GeneratedAt = now.ToString("O"),
            Days = days,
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
                file => file.CreatedAt >= periodStart,
                cancellationToken),
            BytesInPeriod = await files
                .Where(file => file.CreatedAt >= periodStart)
                .SumAsync(file => (long?)file.FileSize, cancellationToken) ?? 0,
            ImagesMissingAltText = await files.LongCountAsync(
                file => file.MimeType.StartsWith("image/") &&
                    (file.AltText == null || file.AltText == string.Empty),
                cancellationToken)
        };
        response.OtherFiles = response.TotalFiles - response.ImageFiles -
            response.DocumentFiles - response.VideoFiles;

        var activity = await files
            .Where(file => file.CreatedAt >= periodStart && file.CreatedAt <= now)
            .GroupBy(file => file.CreatedAt.Date)
            .Select(group => new
            {
                Date = group.Key,
                FileCount = group.LongCount(),
                ByteCount = group.Sum(file => file.FileSize)
            })
            .ToDictionaryAsync(item => item.Date, cancellationToken);
        for (var date = periodStart; date <= now.Date; date = date.AddDays(1))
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
