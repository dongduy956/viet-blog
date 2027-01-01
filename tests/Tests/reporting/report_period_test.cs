using Contracts.Protos.Auth;
using Contracts.Protos.Media;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class report_period_test(host_reporting host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task a_day_starts_at_midnight_in_vietnam()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var midnight = VietnamDay.Today;
        db.Posts.Add(new ReportPostEntity { Id = 1, Title = "Post", Slug = "post", Status = "draft", CreatedAt = midnight.AddDays(-50) });
        db.PostViews.AddRange(
            new ReportPostViewEntity { Id = 1, PostId = 1, ViewedAt = midnight },
            new ReportPostViewEntity { Id = 2, PostId = 1, ViewedAt = midnight.AddSeconds(-1) },
            new ReportPostViewEntity { Id = 3, PostId = 1, ViewedAt = midnight.AddSeconds(-2) });
        await db.SaveChangesAsync();

        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "posts:1");
        var activity = (await scope.ServiceProvider.GetRequiredService<IAdminContentDashboardService>()
            .GetAsync(new AdminContentDashboardQuery { Days = 7 })).ShouldSucceed().Activity;

        Assert.Equal(VietnamDay.Label(midnight), activity[^1].Date);
        Assert.Equal(1, activity[^1].ViewCount);
        Assert.Equal(2, activity[^2].ViewCount);
    }

    [Fact]
    public async Task previous_totals_cover_only_the_equally_long_period_before()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var start = VietnamDay.Today.AddDays(-6);
        // In the period, its first moment, the last moment before it, the first moment of the previous period, and too old.
        DateTime[] moments = [start.AddDays(1), start, start.AddSeconds(-1), start.AddDays(-7), start.AddDays(-7).AddSeconds(-1)];
        for (var index = 0; index < moments.Length; index++)
        {
            db.Users.Add(new ReportUserEntity { Id = index + 1, Username = $"user-{index}", CreatedAt = moments[index] });
            db.MediaFiles.Add(new ReportMediaFileEntity
            {
                Id = index + 1, MimeType = "image/png", FileSize = 10, CreatedAt = moments[index]
            });
            db.NewsletterSubscriptions.Add(new ReportNewsletterSubscriptionEntity
            {
                Id = index + 1, IsActive = false, SubscribedAt = moments[index], UnsubscribedAt = moments[index]
            });
            db.TelegramSubscriptions.Add(new ReportTelegramSubscriptionEntity
            {
                Id = index + 1, IsActive = true, SubscribedAt = moments[index]
            });
        }
        await db.SaveChangesAsync();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "users:1", "media:1", "notifications:1");

        var identity = (await scope.ServiceProvider.GetRequiredService<IdentityDashboardService>()
            .GetAsync(new AdminIdentityDashboardQuery { Days = 7 })).ShouldSucceed();
        Assert.Equal(2, identity.NewUsersInPeriod);
        Assert.Equal(2, identity.PreviousNewUsers);

        var media = (await scope.ServiceProvider.GetRequiredService<MediaDashboardService>()
            .GetAsync(new AdminMediaDashboardQuery { Days = 7 })).ShouldSucceed();
        Assert.Equal(2, media.FilesInPeriod);
        Assert.Equal(2, media.PreviousTotals.FileCount);
        Assert.Equal(20, media.PreviousTotals.ByteCount);

        var audience = (await scope.ServiceProvider.GetRequiredService<AdminNotificationDashboardService>()
            .GetAsync(new AdminNotificationDashboardQuery { Days = 7 })).ShouldSucceed();
        Assert.Equal(2, audience.NewsletterSubscribersInPeriod);
        Assert.Equal(2, audience.TelegramSubscribersInPeriod);
        Assert.Equal(2, audience.Activity.Sum(day => day.NewsletterUnsubscriptions));
        Assert.Equal(2, audience.PreviousTotals.NewsletterSubscriptions);
        Assert.Equal(2, audience.PreviousTotals.TelegramSubscriptions);
        Assert.Equal(2, audience.PreviousTotals.NewsletterUnsubscriptions);
        Assert.Equal(0, audience.PreviousTotals.TelegramUnsubscriptions);
    }
}
