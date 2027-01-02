using Contracts.Protos.Reporting;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class metric_report_test(host_reporting host) : IAsyncLifetime
{
    private static readonly DateTime May = new(2026, 5, 10, 3, 0, 0, DateTimeKind.Utc);

    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("posts_published", 2)]
    [InlineData("posts_created", 3)]
    [InlineData("views", 4)]
    [InlineData("comments", 2)]
    [InlineData("users_registered", 2)]
    [InlineData("users_logged_in", 1)]
    [InlineData("media_files", 2)]
    [InlineData("media_bytes", 300)]
    [InlineData("newsletter_subscribed", 2)]
    [InlineData("newsletter_unsubscribed", 1)]
    [InlineData("telegram_subscribed", 1)]
    [InlineData("telegram_unsubscribed", 0)]
    [InlineData("broadcasts", 2)]
    [InlineData("broadcast_recipients", 30)]
    public async Task every_metric_has_a_total(string metric, long expected)
    {
        await SeedAsync();

        Assert.Equal(expected, (await RunAsync(new MetricReportQuery { Metric = metric })).ShouldSucceed().Total);
    }

    [Theory]
    [InlineData("views", "author", "Lan=3;minh=1")]
    [InlineData("views", "category", "Backend=3;None=1")]
    [InlineData("views", "tag", "C#=3;SQL=3;None=1")]
    [InlineData("views", "post", "First=3;Second=1")]
    [InlineData("comments", "status", "approved=1;spam=1")]
    [InlineData("users_registered", "role", "Admin=1;Editor=1;No role=1")]
    [InlineData("media_bytes", "type", "image/png=200;image/jpeg=100")]
    [InlineData("broadcast_recipients", "channel", "email=20;telegram=10")]
    [InlineData("posts_created", "month", "2026-04=1;2026-05=2")]
    [InlineData("posts_created", "year", "2026=3")]
    public async Task values_are_grouped_and_labelled(string metric, string groupBy, string expected)
    {
        await SeedAsync();

        var report = (await RunAsync(new MetricReportQuery { Metric = metric, GroupBy = groupBy })).ShouldSucceed();

        Assert.Equal(expected, string.Join(";", report.Rows.Select(row => $"{row.Label}={row.Value}")));
        Assert.Equal(report.Rows.Count, report.GroupCount);
    }

    [Fact]
    public async Task days_follow_vietnam_time()
    {
        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
            // 23:30 on the 9th and 00:30 on the 10th in Vietnam.
            db.Users.AddRange(User(1, "a", May.Date.AddHours(-7.5)), User(2, "b", May.Date.AddHours(-6.5)));
            await db.SaveChangesAsync();
        }

        var report = (await RunAsync(new MetricReportQuery
        {
            Metric = "users_registered",
            GroupBy = "day",
            From = May.AddDays(-5).ToTimestamp(),
            To = May.AddDays(5).ToTimestamp()
        })).ShouldSucceed();

        Assert.Equal([("2026-05-09", 1L), ("2026-05-10", 1L)], report.Rows.Select(row => (row.Key, row.Value)));
    }

    [Fact]
    public async Task period_category_author_status_and_limit_narrow_the_result()
    {
        await SeedAsync();

        // Category 5 is the parent of the category the first post is in.
        Assert.Equal(3, (await RunAsync(new MetricReportQuery { Metric = "views", CategoryId = 5 })).ShouldSucceed().Total);
        Assert.Equal(1, (await RunAsync(new MetricReportQuery { Metric = "views", AuthorId = 2 })).ShouldSucceed().Total);
        Assert.Equal(1, (await RunAsync(new MetricReportQuery { Metric = "comments", Status = "spam" })).ShouldSucceed().Total);
        Assert.Equal(1, (await RunAsync(new MetricReportQuery
        {
            Metric = "posts_created",
            To = May.AddDays(-10).ToTimestamp()
        })).ShouldSucceed().Total);
        var top = (await RunAsync(new MetricReportQuery { Metric = "views", GroupBy = "post", Limit = 1 })).ShouldSucceed();
        Assert.Equal(("First", 2L, 4L), (Assert.Single(top.Rows).Label, top.GroupCount, top.Total));
    }

    [Theory]
    [InlineData("sales", "", "", -5, 0)]
    [InlineData("media_files", "author", "", -5, 0)]
    [InlineData("views", "", "approved", -5, 0)]
    [InlineData("views", "", "", 0, -5)]
    [InlineData("views", "", "", 5, 9)]
    [InlineData("views", "day", "", -400, 0)]
    public async Task unusable_request_says_what_to_change(string metric, string groupBy, string status, int fromDays, int toDays)
    {
        var now = DateTime.UtcNow;

        var error = Assert.Single((await RunAsync(new MetricReportQuery
        {
            Metric = metric,
            GroupBy = groupBy,
            Status = status,
            From = now.AddDays(fromDays).ToTimestamp(),
            To = now.AddDays(toDays).ToTimestamp()
        })).Errors);

        Assert.Equal(400, error.StatusCode);
        Assert.NotEmpty(error.Message);
    }

    [Theory]
    [InlineData("views", "comments:1", "posts:1")]
    [InlineData("comments", "posts:1", "comments:1")]
    [InlineData("users_registered", "posts:1", "users:1")]
    [InlineData("media_files", "posts:1", "media:1")]
    [InlineData("broadcasts", "posts:1", "notifications:1")]
    public async Task each_metric_needs_its_own_permission(string metric, string held, string needed)
    {
        var error = Assert.Single((await RunAsync(new MetricReportQuery { Metric = metric }, held)).Errors);

        Assert.Equal(403, error.StatusCode);
        Assert.Contains(needed, error.Message);
    }

    private async Task<Contracts.Results.ServiceResult<MetricReport>> RunAsync(MetricReportQuery query, params string[] permissions)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        using var user = CurrentUserTestContext.Use(scope.ServiceProvider,
            permissions.Length > 0 ? permissions : ["posts:1", "comments:1", "users:1", "media:1", "notifications:1"]);
        return await scope.ServiceProvider.GetRequiredService<MetricReportService>().GetAsync(query);
    }

    [Fact]
    public async Task short_link_dashboard_and_metrics_count_open_days_and_ignore_deleted_links()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var today = new ReportPeriod(7).Start.AddDays(6);
        db.ShortLinks.AddRange(
            new ReportShortLinkEntity { Id = 1, Code = "spring", TargetType = "url", CreatedAt = today.AddDays(-8),
                HasPassword = true, IsActive = true, UtmCampaign = "sale" },
            new ReportShortLinkEntity { Id = 2, Code = "old", TargetType = "post", CreatedAt = today,
                IsActive = true, ExpiresAt = today, IsShared = true },
            new ReportShortLinkEntity { Id = 3, Code = "off", CreatedAt = today, ExpiresAt = today });
        db.ShortLinkClicks.AddRange(
            new ReportShortLinkClickEntity { Id = 1, LinkId = 1, Clicks = 5, DayStartUtc = today, Source = "google", Device = "desktop" },
            new ReportShortLinkClickEntity { Id = 2, LinkId = 1, Clicks = 3, DayStartUtc = today.AddDays(-7), Source = "direct", Device = "mobile" },
            new ReportShortLinkClickEntity { Id = 3, LinkId = 99, Clicks = 10, DayStartUtc = today });
        await db.SaveChangesAsync();
        using var user = CurrentUserTestContext.Use(scope.ServiceProvider, ["short_links:1"]);
        var service = scope.ServiceProvider.GetRequiredService<ShortLinkDashboardService>();
        var data = (await service.GetAsync(new AdminShortLinkDashboardQuery { Days = 7 })).ShouldSucceed();
        Assert.Equal((3L, 1L, 1L, 1L), (data.TotalLinks, data.ActiveLinks, data.ExpiredLinks, data.DisabledLinks));
        Assert.Equal((1L, 1L), (data.ProtectedLinks, data.SharedLinks));
        Assert.Equal((5L, 2L, 3L, 1L), (data.OpensInPeriod, data.CreatedInPeriod, data.PreviousTotals.Opens, data.PreviousTotals.Created));
        Assert.Equal(7, data.Activity.Count);
        Assert.Equal(5, data.Activity.Last().Opens);
        Assert.Equal("/s/spring", Assert.Single(data.TopLinks).Label);
        Assert.Equal("google", Assert.Single(data.Sources).Label);
        Assert.Equal("desktop", Assert.Single(data.Devices).Label);
        var query = new MetricReportQuery { Metric = "short_link_clicks", ShortLinkCode = "SPRING", From = Timestamp.FromDateTime(today) };
        foreach (var group in new[] { "link", "source", "device", "origin", "password", "status", "campaign", "type", "day" })
        {
            query.GroupBy = group;
            var result = (await RunAsync(query, "short_links:1")).ShouldSucceed();
            Assert.Equal(5, Assert.Single(result.Rows).Value);
        }
        query.Metric = "short_links_created";
        query.ShortLinkCode = "";
        Assert.Equal(2, (await RunAsync(query, "short_links:1")).ShouldSucceed().Total);
    }

    private async Task SeedAsync()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        db.Users.AddRange(
            User(1, "lan", May, "Lan", "[\"Admin\",\"Editor\"]", May.AddDays(1)),
            User(2, "minh", May));
        db.Categories.Add(new ReportCategoryEntity { Id = 6, Name = "Backend" });
        db.Tags.AddRange(new ReportTagEntity { Id = 1, Name = "C#" }, new ReportTagEntity { Id = 2, Name = "SQL" });
        db.Posts.AddRange(
            new ReportPostEntity
            {
                Id = 1, AuthorId = 1, CategoryId = 6, CategoryIdsJson = "[6,5]", AllTagIdsJson = "[1,2]", Title = "First",
                Slug = "first", Status = "published", CreatedAt = May, PublishedAt = May
            },
            new ReportPostEntity { Id = 2, AuthorId = 2, Title = "Second", Slug = "second", Status = "published", CreatedAt = May, PublishedAt = May },
            new ReportPostEntity { Id = 3, AuthorId = 2, Title = "Third", Slug = "third", Status = "draft", CreatedAt = May.AddDays(-20) });
        db.PostViews.AddRange(Enumerable.Range(1, 4)
            .Select(id => new ReportPostViewEntity { Id = id, PostId = id == 4 ? 2 : 1, ViewedAt = May }));
        db.Comments.AddRange(
            new ReportCommentEntity { Id = 1, PostId = 1, Status = "approved", CreatedAt = May },
            new ReportCommentEntity { Id = 2, PostId = 1, Status = "spam", CreatedAt = May });
        db.MediaFiles.AddRange(
            new ReportMediaFileEntity { Id = 1, MimeType = "image/png", FileSize = 200, CreatedAt = May },
            new ReportMediaFileEntity { Id = 2, MimeType = "image/jpeg", FileSize = 100, CreatedAt = May });
        db.NewsletterSubscriptions.AddRange(
            new ReportNewsletterSubscriptionEntity { Id = 1, Email = "a@example.com", IsActive = true, SubscribedAt = May },
            new ReportNewsletterSubscriptionEntity { Id = 2, Email = "b@example.com", SubscribedAt = May, UnsubscribedAt = May });
        db.TelegramSubscriptions.Add(new ReportTelegramSubscriptionEntity { Id = 1, TelegramUserId = 1, IsActive = true, SubscribedAt = May });
        db.BroadcastJobs.AddRange(
            new ReportBroadcastJobEntity { Id = 1, Channel = "email", Status = "completed", RecipientCount = 20, CreatedAt = May },
            new ReportBroadcastJobEntity { Id = 2, Channel = "telegram", Status = "completed", RecipientCount = 10, CreatedAt = May });
        await db.SaveChangesAsync();
    }

    private static ReportUserEntity User(
        long id, string username, DateTime createdAt, string displayName = "", string roles = "[]", DateTime? lastLoginAt = null) => new()
    {
        Id = id,
        Email = $"{username}@example.com",
        Username = username,
        DisplayName = displayName,
        RoleNamesJson = roles,
        IsActive = true,
        CreatedAt = createdAt,
        LastLoginAt = lastLoginAt
    };
}
