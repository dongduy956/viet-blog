using Contracts.Protos.Media;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class media_dashboard_query_test(host_reporting host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task classifies_files_and_sums_totals_period_bytes_and_missing_alt_text()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.MediaFiles.AddRange(
            File(1, "image/jpeg", 100, today, null),
            File(2, "image/png", 200, today.AddDays(-1), string.Empty),
            File(3, "application/pdf", 300, today.AddDays(-2)),
            File(4, "text/plain", 400, today.AddDays(-3)),
            File(5, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", 500, today.AddDays(-4)),
            File(6, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 600, today.AddDays(-5)),
            File(7, "video/mp4", 700, today.AddDays(-6)),
            File(8, "audio/mpeg", 800, today.AddDays(-10)));
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "media:1");
        var service = scope.ServiceProvider.GetRequiredService<MediaDashboardService>();
        var result = await service.GetAsync(new AdminMediaDashboardQuery { Days = 7, TopLimit = 10 });

        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        var dashboard = Assert.IsType<AdminMediaDashboard>(result.Value);
        Assert.Equal(8, dashboard.TotalFiles);
        Assert.Equal(3_600, dashboard.TotalBytes);
        Assert.Equal(2, dashboard.ImageFiles);
        Assert.Equal(4, dashboard.DocumentFiles);
        Assert.Equal(1, dashboard.VideoFiles);
        Assert.Equal(1, dashboard.OtherFiles);
        Assert.Equal(7, dashboard.FilesInPeriod);
        Assert.Equal(2_800, dashboard.BytesInPeriod);
        Assert.Equal(2, dashboard.ImagesMissingAltText);
    }

    [Fact]
    public async Task orders_top_mime_by_count_then_bytes_and_zero_fills_daily_activity()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.MediaFiles.AddRange(
            File(1, "image/jpeg", 500, today),
            File(2, "image/jpeg", 100, today.AddDays(-1)),
            File(3, "image/png", 100, today),
            File(4, "image/png", 200, today),
            File(5, "video/mp4", 900, today.AddDays(-2)));
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "media:1");
        var service = scope.ServiceProvider.GetRequiredService<MediaDashboardService>();
        var result = await service.GetAsync(new AdminMediaDashboardQuery { Days = 7, TopLimit = 3 });

        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        var dashboard = Assert.IsType<AdminMediaDashboard>(result.Value);
        Assert.Collection(
            dashboard.TopMimeTypes,
            item =>
            {
                Assert.Equal("image/jpeg", item.MimeType);
                Assert.Equal(2, item.FileCount);
                Assert.Equal(600, item.ByteCount);
            },
            item =>
            {
                Assert.Equal("image/png", item.MimeType);
                Assert.Equal(2, item.FileCount);
                Assert.Equal(300, item.ByteCount);
            },
            item =>
            {
                Assert.Equal("video/mp4", item.MimeType);
                Assert.Equal(1, item.FileCount);
                Assert.Equal(900, item.ByteCount);
            });

        Assert.Equal(7, dashboard.Activity.Count);
        var emptyDay = Assert.Single(
            dashboard.Activity,
            item => item.Date == today.AddDays(-3).ToString("yyyy-MM-dd"));
        Assert.Equal(0, emptyDay.FileCount);
        Assert.Equal(0, emptyDay.ByteCount);

        var videoDay = Assert.Single(
            dashboard.Activity,
            item => item.Date == today.AddDays(-2).ToString("yyyy-MM-dd"));
        Assert.Equal(1, videoDay.FileCount);
        Assert.Equal(900, videoDay.ByteCount);
    }

    [Theory]
    [InlineData(0, 0, 30, 5)]
    [InlineData(1, 1, 7, 3)]
    [InlineData(999, 999, 90, 10)]
    public async Task applies_days_and_top_limit_defaults_and_clamps(
        int days,
        int topLimit,
        int expectedDays,
        int expectedTopLimit)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.MediaFiles.AddRange(Enumerable.Range(1, 12).Select(index =>
            File(index, $"application/x-reporting-{index}", index, today)));
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "media:1");
        var service = scope.ServiceProvider.GetRequiredService<MediaDashboardService>();
        var result = await service.GetAsync(new AdminMediaDashboardQuery
        {
            Days = days,
            TopLimit = topLimit
        });

        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        var dashboard = Assert.IsType<AdminMediaDashboard>(result.Value);
        Assert.Equal(expectedDays, dashboard.Days);
        Assert.Equal(expectedDays, dashboard.Activity.Count);
        Assert.Equal(expectedTopLimit, dashboard.TopMimeTypes.Count);
    }

    [Fact]
    public async Task rejects_user_without_media_permission()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "posts:1");
        var service = scope.ServiceProvider.GetRequiredService<MediaDashboardService>();

        var result = await service.GetAsync(new AdminMediaDashboardQuery());

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(403, error.StatusCode);
        Assert.Equal("forbidden", error.Code);
    }

    private static ReportMediaFileEntity File(
        long id,
        string mimeType,
        long fileSize,
        DateTime createdAt,
        string? altText = "alt") =>
        new()
        {
            Id = id,
            MimeType = mimeType,
            FileSize = fileSize,
            AltText = altText,
            CreatedAt = createdAt
        };
}


