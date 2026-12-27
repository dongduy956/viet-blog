using Contracts.Protos.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class broadcast_dashboard_query_test(host_reporting host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task aggregates_status_schedule_period_and_recipient_totals()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.BroadcastJobs.AddRange(
            Broadcast(1, "pending", "email", 100, 0, 0, today.AddDays(-1).AddHours(9), today.AddDays(2).AddHours(9)),
            Broadcast(2, "pending", "telegram", 50, 0, 0, today.AddDays(-2).AddHours(10), today.AddDays(-1).AddHours(10)),
            Broadcast(3, "processing", "email", 80, 30, 5, today.AddDays(-3).AddHours(11)),
            Broadcast(4, "completed", "telegram", 120, 115, 5, today.AddDays(-4).AddHours(12)),
            Broadcast(5, "failed", "email", 40, 10, 30, today.AddDays(-10).AddHours(13)),
            Broadcast(6, "paused", "push", 20, 4, 2, today.AddDays(-1).AddHours(14)));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, days: 7, recentLimit: 10);

        Assert.Equal(6, dashboard.TotalBroadcasts);
        Assert.Equal(2, dashboard.PendingBroadcasts);
        Assert.Equal(1, dashboard.ProcessingBroadcasts);
        Assert.Equal(1, dashboard.CompletedBroadcasts);
        Assert.Equal(1, dashboard.FailedBroadcasts);
        Assert.Equal(1, dashboard.ScheduledBroadcasts);
        Assert.Equal(5, dashboard.BroadcastsInPeriod);
        Assert.Equal(410, dashboard.TotalRecipients);
        Assert.Equal(159, dashboard.DeliveredRecipients);
        Assert.Equal(42, dashboard.FailedRecipients);
        var email = Assert.Single(dashboard.PeriodChannels, channel => channel.Channel == "email");
        Assert.Equal(2, email.BroadcastCount);
        Assert.Equal(180, email.RecipientCount);
        Assert.Equal(30, email.Succeeded);
        Assert.Equal(5, email.Failed);
    }

    [Fact]
    public async Task channels_are_aggregated_and_ordered_and_activity_zero_fills_missing_days()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;
        var emailDay = today.AddDays(-1).AddHours(9);
        var telegramDay = today.AddDays(-3).AddHours(10);

        db.BroadcastJobs.AddRange(
            Broadcast(1, "completed", "email", 100, 100, 0, emailDay),
            Broadcast(2, "completed", "email", 50, 50, 0, emailDay.AddHours(1)),
            Broadcast(3, "completed", "telegram", 80, 80, 0, telegramDay),
            Broadcast(4, "completed", "telegram", 20, 20, 0, telegramDay.AddHours(1)),
            Broadcast(5, "completed", "push", 10, 10, 0, today.AddDays(-10).AddHours(9)));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, days: 7, recentLimit: 10);

        Assert.Equal(
            [("email", 2L, 150L), ("telegram", 2L, 100L), ("push", 1L, 10L)],
            dashboard.Channels.Select(item => (item.Channel, item.BroadcastCount, item.RecipientCount)).ToArray());

        Assert.Equal(7, dashboard.Activity.Count);
        var activity = dashboard.Activity.ToDictionary(day => day.Date, StringComparer.Ordinal);
        Assert.Equal(2, activity[emailDay.ToString("yyyy-MM-dd")].BroadcastCount);
        Assert.Equal(150, activity[emailDay.ToString("yyyy-MM-dd")].RecipientCount);
        Assert.Equal(2, activity[telegramDay.ToString("yyyy-MM-dd")].BroadcastCount);
        Assert.Equal(100, activity[telegramDay.ToString("yyyy-MM-dd")].RecipientCount);

        var populatedDates = new HashSet<string>(StringComparer.Ordinal)
        {
            emailDay.ToString("yyyy-MM-dd"),
            telegramDay.ToString("yyyy-MM-dd")
        };
        Assert.All(
            dashboard.Activity.Where(day => !populatedDates.Contains(day.Date)),
            day =>
            {
                Assert.Equal(0, day.BroadcastCount);
                Assert.Equal(0, day.RecipientCount);
            });
    }

    [Fact]
    public async Task recent_broadcasts_are_newest_first_and_map_all_dashboard_statuses()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.BroadcastJobs.AddRange(
            Broadcast(1, "pending", "email", 10, 0, 0, today.AddDays(-5).AddHours(9)),
            Broadcast(2, "processing", "email", 20, 1, 0, today.AddDays(-4).AddHours(9)),
            Broadcast(3, "completed", "telegram", 30, 30, 0, today.AddDays(-3).AddHours(9)),
            Broadcast(4, "failed", "telegram", 40, 5, 35, today.AddDays(-2).AddHours(9)),
            Broadcast(5, "paused", "push", 50, 10, 2, today.AddDays(-1).AddHours(9), today.AddDays(1).AddHours(9)));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, days: 7, recentLimit: 10);

        Assert.Equal(["5", "4", "3", "2", "1"], dashboard.RecentBroadcasts.Select(item => item.Id).ToArray());
        Assert.Equal(
            ["paused", "Failed", "Completed", "Processing", "Pending"],
            dashboard.RecentBroadcasts.Select(item => item.Status).ToArray());
        Assert.Equal("Subject 5", dashboard.RecentBroadcasts[0].Subject);
        Assert.Equal("push", dashboard.RecentBroadcasts[0].Channel);
        Assert.Equal(50, dashboard.RecentBroadcasts[0].RecipientCount);
        Assert.Equal(10, dashboard.RecentBroadcasts[0].Succeeded);
        Assert.Equal(2, dashboard.RecentBroadcasts[0].Failed);
        Assert.False(string.IsNullOrWhiteSpace(dashboard.RecentBroadcasts[0].ScheduledAt));
        Assert.False(string.IsNullOrWhiteSpace(dashboard.RecentBroadcasts[0].CreatedAt));
    }

    [Theory]
    [InlineData(0, 30, 0, 5)]
    [InlineData(1, 7, 1, 3)]
    [InlineData(999, 90, 999, 10)]
    public async Task days_and_recent_limit_use_defaults_and_clamp_to_supported_ranges(
        int requestedDays,
        int expectedDays,
        int requestedRecentLimit,
        int expectedRecentCount)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.BroadcastJobs.AddRange(Enumerable.Range(1, 12).Select(index =>
            Broadcast(
                index,
                "completed",
                "email",
                index,
                index,
                0,
                today.AddDays(-index).AddHours(9))));
        await db.SaveChangesAsync();

        var dashboard = await GetDashboardAsync(scope.ServiceProvider, requestedDays, requestedRecentLimit);

        Assert.Equal(expectedDays, dashboard.Days);
        Assert.Equal(expectedDays, dashboard.Activity.Count);
        Assert.Equal(expectedRecentCount, dashboard.RecentBroadcasts.Count);
    }

    [Fact]
    public async Task returns_forbidden_without_notifications_permission()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider);
        var service = scope.ServiceProvider.GetRequiredService<AdminBroadcastDashboardService>();

        var result = await service.GetAsync(new AdminBroadcastDashboardQuery { Days = 30, RecentLimit = 5 });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(403, error.StatusCode);
        Assert.Equal("forbidden", error.Code);
    }

    private async Task<AdminBroadcastDashboard> GetDashboardAsync(
        IServiceProvider serviceProvider,
        int days,
        int recentLimit)
    {
        using var currentUser = CurrentUserTestContext.Use(serviceProvider, "notifications:1");
        var service = serviceProvider.GetRequiredService<AdminBroadcastDashboardService>();
        return (await service.GetAsync(new AdminBroadcastDashboardQuery
        {
            Days = days,
            RecentLimit = recentLimit
        })).ShouldSucceed();
    }

    private static ReportBroadcastJobEntity Broadcast(
        long id,
        string status,
        string channel,
        int recipientCount,
        int succeeded,
        int failed,
        DateTime createdAt,
        DateTime? scheduledAt = null) =>
        new()
        {
            Id = id,
            RequestedBy = 1,
            Status = status,
            IsScheduled = scheduledAt.HasValue,
            ScheduledAt = scheduledAt,
            CreatedAt = createdAt,
            EntityUpdatedAt = createdAt,
            Channel = channel,
            Subject = $"Subject {id}",
            RecipientCount = recipientCount,
            Succeeded = succeeded,
            Failed = failed
        };
}


