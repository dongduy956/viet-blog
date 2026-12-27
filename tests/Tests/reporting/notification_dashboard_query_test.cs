using Contracts.Protos.Notification;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class notification_dashboard_query_test(host_reporting host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task aggregates_newsletter_and_telegram_subscribers_for_requested_period()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;

        db.AddRange(
            Newsletter(1, isActive: true, today.AddDays(-2).AddHours(9)),
            Newsletter(2, isActive: false, today.AddDays(-3).AddHours(10)),
            Newsletter(3, isActive: true, today.AddDays(-20).AddHours(11)),
            Telegram(11, userId: 101, isActive: true, today.AddDays(-1).AddHours(9)),
            Telegram(12, userId: null, isActive: false, today.AddDays(-4).AddHours(10)),
            Telegram(13, userId: 103, isActive: true, today.AddDays(-20).AddHours(11)));
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "notifications:1");
        var service = scope.ServiceProvider.GetRequiredService<AdminNotificationDashboardService>();

        var dashboard = (await service.GetAsync(new AdminNotificationDashboardQuery { Days = 7 }))
            .ShouldSucceed();

        Assert.Equal(7, dashboard.Days);
        Assert.Equal(3, dashboard.TotalNewsletterSubscribers);
        Assert.Equal(2, dashboard.ActiveNewsletterSubscribers);
        Assert.Equal(2, dashboard.NewsletterSubscribersInPeriod);
        Assert.Equal(3, dashboard.TotalTelegramSubscribers);
        Assert.Equal(2, dashboard.ActiveTelegramSubscribers);
        Assert.Equal(2, dashboard.LinkedTelegramSubscribers);
        Assert.Equal(2, dashboard.TelegramSubscribersInPeriod);
        Assert.Equal(4, dashboard.ActiveAudience);
    }

    [Fact]
    public async Task activity_contains_every_day_and_zero_fills_days_without_subscriptions()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = DateTime.UtcNow.Date;
        var newsletterDate = today.AddDays(-4).AddHours(9);
        var telegramDate = today.AddDays(-2).AddHours(10);

        var stopped = Newsletter(2, false, today.AddDays(-30));
        stopped.UnsubscribedAt = telegramDate;
        var disconnected = Telegram(12, null, false, today.AddDays(-20));
        disconnected.UnsubscribedAt = newsletterDate;
        var old = Telegram(13, null, false, today.AddDays(-30));
        old.UnsubscribedAt = today.AddDays(-10);
        db.AddRange(stopped, disconnected, old);

        db.AddRange(
            Newsletter(1, isActive: true, newsletterDate),
            Telegram(11, userId: 101, isActive: true, telegramDate));
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "notifications:1");
        var service = scope.ServiceProvider.GetRequiredService<AdminNotificationDashboardService>();

        var dashboard = (await service.GetAsync(new AdminNotificationDashboardQuery { Days = 7 }))
            .ShouldSucceed();

        Assert.Equal(2, dashboard.ActiveAudience);
        Assert.Equal(7, dashboard.Activity.Count);

        var activity = dashboard.Activity.ToDictionary(day => day.Date, StringComparer.Ordinal);
        Assert.Equal(1, dashboard.Activity.Sum(day => day.NewsletterUnsubscriptions));
        Assert.Equal(1, dashboard.Activity.Sum(day => day.TelegramUnsubscriptions));
        Assert.Equal(1, activity[telegramDate.ToString("yyyy-MM-dd")].NewsletterUnsubscriptions);
        Assert.Equal(1, activity[newsletterDate.ToString("yyyy-MM-dd")].TelegramUnsubscriptions);
        Assert.Equal(1, activity[newsletterDate.ToString("yyyy-MM-dd")].NewsletterSubscriptions);
        Assert.Equal(0, activity[newsletterDate.ToString("yyyy-MM-dd")].TelegramSubscriptions);
        Assert.Equal(0, activity[telegramDate.ToString("yyyy-MM-dd")].NewsletterSubscriptions);
        Assert.Equal(1, activity[telegramDate.ToString("yyyy-MM-dd")].TelegramSubscriptions);

        var eventDates = new HashSet<string>(StringComparer.Ordinal)
        {
            newsletterDate.ToString("yyyy-MM-dd"),
            telegramDate.ToString("yyyy-MM-dd")
        };
        var zeroFilledDay = Assert.Single(
            dashboard.Activity.Where(day =>
                !eventDates.Contains(day.Date) &&
                day.NewsletterSubscriptions == 0 &&
                day.TelegramSubscriptions == 0),
            day => day.Date == dashboard.Activity.First(candidate =>
                !eventDates.Contains(candidate.Date)).Date);
        Assert.Equal(0, zeroFilledDay.NewsletterSubscriptions);
        Assert.Equal(0, zeroFilledDay.TelegramSubscriptions);
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(1, 7)]
    [InlineData(999, 90)]
    public async Task days_uses_default_and_clamps_to_supported_range(int requestedDays, int expectedDays)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "notifications:1");
        var service = scope.ServiceProvider.GetRequiredService<AdminNotificationDashboardService>();

        var dashboard = (await service.GetAsync(new AdminNotificationDashboardQuery { Days = requestedDays }))
            .ShouldSucceed();

        Assert.Equal(expectedDays, dashboard.Days);
        Assert.Equal(expectedDays, dashboard.Activity.Count);
    }

    [Fact]
    public async Task returns_forbidden_without_notifications_permission()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider);
        var service = scope.ServiceProvider.GetRequiredService<AdminNotificationDashboardService>();

        var result = await service.GetAsync(new AdminNotificationDashboardQuery { Days = 30 });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(403, error.StatusCode);
        Assert.Equal("forbidden", error.Code);
    }

    private static ReportNewsletterSubscriptionEntity Newsletter(
        long id,
        bool isActive,
        DateTime subscribedAt) =>
        new()
        {
            Id = id,
            Email = $"subscriber-{id}@example.invalid",
            IsActive = isActive,
            SubscribedAt = subscribedAt,
            CreatedAt = subscribedAt,
            EntityUpdatedAt = subscribedAt
        };

    private static ReportTelegramSubscriptionEntity Telegram(
        long id,
        long? userId,
        bool isActive,
        DateTime subscribedAt) =>
        new()
        {
            Id = id,
            UserId = userId,
            TelegramUserId = 10_000 + id,
            IsActive = isActive,
            SubscribedAt = subscribedAt,
            CreatedAt = subscribedAt,
            EntityUpdatedAt = subscribedAt
        };
}


