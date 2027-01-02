using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Contracts.Protos.Media;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Contracts.Protos.Reporting;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Admin;

public sealed record ReportRow(string Key, string Label, long Value);

public sealed record Figure(string Group, string Name, double Value);

public sealed record ReaderFigures(
    long Views, long GuestViews, long SignedInViews, long SignedInReaders, long FinishedReadings, double AverageProgressPercent,
    long Saves, long ApprovedComments);

[McpServerToolType]
public sealed class ReportTools(
    ReportingGrpcService.ReportingGrpcServiceClient reporting,
    PostGrpcService.PostGrpcServiceClient posts,
    StaffLookup staffLookup,
    SiteLookup lookup,
    ToolContext context)
{
    [McpServerTool(Name = "admin_report", ReadOnly = true, UseStructuredContent = true)]
    [RequireStaff]
    [Description("Counts anything over any period, optionally split into groups. The first choice for staff questions with a number, a date " +
        "range, a trend, a ranking or a comparison (\"bao nhiêu\", \"tháng trước\", \"theo ngày\", \"so với\", \"tăng hay giảm\"). To compare two " +
        "periods, call it once per period. total is the sum over the whole period, also when fewer rows are shown.")]
    public async Task<ToolResult<ReportRow>> ReportAsync(
        [Description("""
            posts_published; posts_created = also drafts; views; comments; users_registered = new accounts;
            users_logged_in = accounts whose latest sign-in is in the period; media_files; media_bytes = storage used;
            newsletter_subscribed; newsletter_unsubscribed; telegram_subscribed; telegram_unsubscribed;
            broadcasts = messages sent to subscribers; broadcast_recipients
            short_links_created = new short links; short_link_clicks = opens by day of visit, excluding deleted links
            """)]
        [AllowedValues("posts_published", "posts_created", "views", "comments", "users_registered", "users_logged_in", "media_files",
            "media_bytes", "newsletter_subscribed", "newsletter_unsubscribed", "telegram_subscribed", "telegram_unsubscribed",
            "broadcasts", "broadcast_recipients", "short_links_created", "short_link_clicks")]
        string metric,
        [Description("""
            none = only the total; day (at most 366 days, needs from), month, year: any metric;
            post, author, category, tag: posts, views and comments; status: posts, comments, users, subscribed and broadcasts;
            role: users; type: media or short link target; channel: broadcasts
            link, origin, password, campaign, status: short links (current attributes); source, device: short_link_clicks
            """)]
        [AllowedValues("none", "day", "month", "year", "post", "author", "category", "tag", "status", "role", "type", "channel", "link", "origin", "password", "campaign", "source", "device")]
        string groupBy = "none",
        [Description(ToolInput.FromDescription)] string? from = null,
        [Description(ToolInput.ToDescription)] string? to = null,
        [Description("Only this author. For posts, views and comments.")] string? author = null,
        [Description("Only this category, with its sub-categories. For posts, views and comments.")] string? category = null,
        [Description("Only this post. For views and comments.")] string? post = null,
        [Description("Only this status: published, draft, archived (posts); approved, pending, spam, rejected (comments); " +
            "active, inactive (users, subscribed); pending, processing, completed, failed (broadcasts), active/expired/disabled (short links)")]
        string? status = null,
        [Description("Exact short link code without /s/. Short link metrics only.")] string? shortLinkCode = null,
        [Description("Number of groups to return, 1 to 50. Dates are always complete.")] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new MetricReportQuery
        {
            Metric = metric,
            ShortLinkCode = shortLinkCode?.Trim() ?? "",
            GroupBy = groupBy,
            From = ToolInput.From(from),
            To = ToolInput.To(to),
            Status = status?.Trim().ToLowerInvariant() ?? string.Empty,
            Limit = ToolInput.Limit(limit, 50)
        };
        context.RequireRead(metric switch
        {
            "comments" => "comments",
            "short_links_created" or "short_link_clicks" => "short_links",
            _ when metric.StartsWith("users", StringComparison.Ordinal) => "users",
            _ when metric.StartsWith("media", StringComparison.Ordinal) => "media",
            _ when metric.StartsWith("newsletter", StringComparison.Ordinal) ||
                metric.StartsWith("telegram", StringComparison.Ordinal) ||
                metric.StartsWith("broadcast", StringComparison.Ordinal) => "notifications",
            _ => "posts"
        });
        if (groupBy == "author") context.RequireRead("users");
        var by = string.IsNullOrWhiteSpace(author) ? null : await lookup.AuthorAsync(author, cancellationToken);
        var inCategory = string.IsNullOrWhiteSpace(category) ? null : await lookup.CategoryAsync(category, cancellationToken);
        var onPost = string.IsNullOrWhiteSpace(post) ? null : await staffLookup.PostAsync(post, cancellationToken);
        query.AuthorId = by?.Id ?? 0;
        query.CategoryId = inCategory?.Id ?? 0;
        query.PostId = onPost?.Id ?? 0;

        var report = await ToolCall.RunAsync(reporting.GetMetricReportAsync(query, cancellationToken: cancellationToken));
        var rows = groupBy == "none"
            ? [new ReportRow("total", "total", report.Total)]
            : report.Rows.Select(row => new ReportRow(groupBy == "campaign" ? PersonalData.Redact(row.Key) : row.Key,
                PersonalData.Redact(row.Label), row.Value)).ToList();
        return new(rows, [metric.StartsWith("short_link", StringComparison.Ordinal) ? LinkReport() : Dashboard()])
        {
            Total = report.Total,
            Note = ToolText.Notes(
                ToolText.Filters(("author", by == null ? null : SiteLookup.NameOf(by)), ("category", inCategory?.Name), ("post", onPost?.Title)),
                metric == "users_logged_in" ? "Each account is counted once, on its latest sign-in only. Earlier sign-ins are not kept." : null,
                groupBy is "day" or "month" or "year" ? "Periods that are not listed have 0." : null,
                report.GroupCount > rows.Count ? $"Only the {rows.Count} largest of {report.GroupCount} groups are listed." : null,
                groupBy is "tag" or "role" ? "One item can be in several groups, so the groups can add up to more than total." : null)
        };
    }

    [McpServerTool(Name = "admin_dashboard", ReadOnly = true, UseStructuredContent = true)]
    [RequireStaff]
    [Description("The figures of the admin dashboard for one area: current totals by status, the last days, and the top items. Use for an " +
        "overview of an area (\"tình hình bài viết\", \"tổng quan\", \"còn bao nhiêu bình luận chờ duyệt\", \"bao nhiêu người dùng đang hoạt động\", " +
        "\"dung lượng\"). For a date range or a trend use admin_report.")]
    public async Task<ToolResult<Figure>> DashboardAsync(
        [Description("content = posts, views, comments, categories, tags, series; users = accounts and roles; media = files and storage; " +
            "subscribers = newsletter and Telegram; broadcasts = messages sent; short_links = short link usage, top links, devices and sources")]
        [AllowedValues("content", "users", "media", "subscribers", "broadcasts", "short_links")]
        string area = "content",
        [Description("Days counted back from today for the period figures, 7 to 90")] int days = 30,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(area, "area", "content", "users", "media", "subscribers", "broadcasts", "short_links");
        var period = Math.Clamp(days, 7, 90);
        List<Figure> figures = area switch
        {
            "content" => await ContentAsync(period, cancellationToken),
            "users" => await UsersAsync(period, cancellationToken),
            "short_links" => await LinksAsync(period, cancellationToken),
            "media" => await MediaAsync(period, cancellationToken),
            "subscribers" => await SubscribersAsync(period, cancellationToken),
            _ => await BroadcastsAsync(period, cancellationToken)
        };
        return new(figures, [area == "short_links" ? LinkReport() : Dashboard()])
        {
            Note = $"\"period\" means the last {period} days. Areas the person may not read are left out."
        };
    }

    [McpServerTool(Name = "admin_readers", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("posts", 1)]
    [Description("How people read: guest and signed-in views, number of signed-in readers, readings finished, average progress, saves and " +
        "comments, for the whole site or one post and any period. Use for \"do people finish reading\" (\"đọc hết bài không\", \"tỷ lệ đọc xong\") " +
        "and \"guests or members\" (\"khách hay thành viên\").")]
    public async Task<ToolResult<ReaderFigures>> ReadersAsync(
        [Description("Title, slug or link of one post. Leave out for the whole site.")] string? post = null,
        [Description(ToolInput.FromDescription)] string? from = null,
        [Description(ToolInput.ToDescription)] string? to = null,
        CancellationToken cancellationToken = default)
    {
        var query = new ReadingReportQuery { From = ToolInput.From(from), To = ToolInput.To(to) };
        var onPost = string.IsNullOrWhiteSpace(post) ? null : await staffLookup.PostAsync(post, cancellationToken);
        query.PostId = onPost?.Id ?? 0;
        var report = await ToolCall.RunAsync(posts.GetReadingReportAsync(query, cancellationToken: cancellationToken));
        return new([new ReaderFigures(
            report.Views, report.GuestViews, report.SignedInViews, report.SignedInReaders, report.CompletedViews,
            report.AverageProgress, report.Saves, report.Comments)], [])
        {
            Note = ToolText.Filters(("post", onPost?.Title)) + " Progress and finished readings are only known for signed-in readers. Country, device and traffic source are not recorded."
        };
    }

    private async Task<List<Figure>> ContentAsync(int days, CancellationToken cancellationToken)
    {
        if (!context.CanRead("posts") && !context.CanRead("comments") && !context.CanRead("categories") &&
            !context.CanRead("tags") && !context.CanRead("series")) context.RequireRead("posts");
        var data = await ToolCall.RunAsync(reporting.GetAdminContentDashboardAsync(
            new AdminContentDashboardQuery { Days = days, TopLimit = 5 }, cancellationToken: cancellationToken));
        List<Figure> figures = [];
        if (data.CanReadPosts)
        {
            figures.AddRange(
            [
                new("posts", "total", data.TotalPosts), new("posts", "published", data.PublishedPosts),
                new("posts", "draft", data.DraftPosts), new("posts", "archived", data.ArchivedPosts),
                new("posts", "featured", data.FeaturedPosts), new("posts", "created in period", data.PostsInPeriod),
                new("posts", "average reading minutes", Math.Round(data.AverageReadingMinutes, 1)),
                new("posts", "all-time views", data.TotalViews), new("posts", "all-time saves", data.TotalSaves),
                new("views", "in period", data.Activity.Sum(day => day.ViewCount)),
                new("views", "in the period before", data.PreviousTotals?.ViewCount ?? 0),
                new("posts", "published in period", data.Activity.Sum(day => day.PostCount)),
                new("posts", "published in the period before", data.PreviousTotals?.PostCount ?? 0)
            ]);
            figures.AddRange(data.PeriodPosts.Select(item => new Figure("post views in period", item.Name, item.ViewCount)));
            figures.AddRange(data.PeriodAuthors.Select(item => new Figure("author views in period", PersonalData.Redact(item.Name), item.ViewCount)));
            figures.AddRange(data.PeriodCategories.Select(item => new Figure("category views in period", item.Name, item.ViewCount)));
        }
        if (data.CanReadComments)
            figures.AddRange(
            [
                new("comments", "total", data.TotalComments), new("comments", "pending", data.PendingComments),
                new("comments", "pending for more than 24 hours", data.PendingOver24Hours),
                new("comments", "approved", data.ApprovedComments), new("comments", "spam", data.SpamComments),
                new("comments", "rejected", data.RejectedComments),
                new("comments", "in period", data.Activity.Sum(day => day.CommentCount)),
                new("comments", "in the period before", data.PreviousTotals?.CommentCount ?? 0)
            ]);
        if (data.CanReadCategories)
        {
            figures.AddRange([new("categories", "total", data.TotalCategories), new("categories", "active", data.ActiveCategories)]);
            figures.AddRange(data.TopCategories.Select(item => new Figure("posts per category", item.Name, item.PostCount)));
        }
        if (data.CanReadTags)
        {
            figures.AddRange([new("tags", "total", data.TotalTags), new("tags", "active", data.ActiveTags)]);
            figures.AddRange(data.TopTags.Select(item => new Figure("posts per tag", item.Name, item.PostCount)));
        }
        if (data.CanReadSeries)
        {
            figures.AddRange([new("series", "total", data.TotalSeries), new("series", "active", data.ActiveSeries)]);
            figures.AddRange(data.TopSeries.Select(item => new Figure("posts per series", item.Name, item.PostCount)));
        }
        return figures;
    }

    private async Task<List<Figure>> UsersAsync(int days, CancellationToken cancellationToken)
    {
        if (!context.CanRead("roles")) context.RequireRead("users");
        var data = await ToolCall.RunAsync(reporting.GetAdminIdentityDashboardAsync(
            new AdminIdentityDashboardQuery { Days = days, TopLimit = 10 }, cancellationToken: cancellationToken));
        List<Figure> figures = [];
        if (data.CanReadUsers)
            figures.AddRange(
            [
                new("users", "total", data.TotalUsers), new("users", "active", data.ActiveUsers),
                new("users", "inactive", data.InactiveUsers), new("users", "e-mail confirmed", data.ConfirmedUsers),
                new("users", "new in period", data.NewUsersInPeriod), new("users", "signed in during period", data.LoggedInUsersInPeriod)
            ]);
        if (data.CanReadRoles)
        {
            figures.AddRange(
            [
                new("roles", "total", data.TotalRoles), new("roles", "active", data.ActiveRoles),
                new("roles", "system", data.SystemRoles), new("roles", "with every permission", data.PrivilegedRoles)
            ]);
            figures.AddRange(data.TopRoles.Select(item => new Figure("users per role", item.Name, item.UserCount)));
        }
        return figures;
    }

    private async Task<List<Figure>> MediaAsync(int days, CancellationToken cancellationToken)
    {
        context.RequireRead("media");
        var data = await ToolCall.RunAsync(reporting.GetAdminMediaDashboardAsync(
            new AdminMediaDashboardQuery { Days = days, TopLimit = 5 }, cancellationToken: cancellationToken));
        List<Figure> figures =
        [
            new("files", "total", data.TotalFiles), new("files", "images", data.ImageFiles), new("files", "documents", data.DocumentFiles),
            new("files", "videos", data.VideoFiles), new("files", "other", data.OtherFiles), new("files", "added in period", data.FilesInPeriod),
            new("files", "images without alternative text", data.ImagesMissingAltText),
            new("storage", "total bytes", data.TotalBytes), new("storage", "bytes added in period", data.BytesInPeriod)
        ];
        figures.AddRange(data.TopMimeTypes.Select(item => new Figure("bytes per file type", item.MimeType, item.ByteCount)));
        return figures;
    }

    private async Task<List<Figure>> SubscribersAsync(int days, CancellationToken cancellationToken)
    {
        context.RequireRead("notifications");
        var data = await ToolCall.RunAsync(reporting.GetAdminNotificationDashboardAsync(
            new AdminNotificationDashboardQuery { Days = days }, cancellationToken: cancellationToken));
        return
        [
            new("newsletter", "total", data.TotalNewsletterSubscribers), new("newsletter", "active", data.ActiveNewsletterSubscribers),
            new("newsletter", "new in period", data.NewsletterSubscribersInPeriod),
            new("newsletter", "left in period", data.Activity.Sum(day => day.NewsletterUnsubscriptions)),
            new("telegram", "total", data.TotalTelegramSubscribers), new("telegram", "active", data.ActiveTelegramSubscribers),
            new("telegram", "linked to an account", data.LinkedTelegramSubscribers),
            new("telegram", "new in period", data.TelegramSubscribersInPeriod),
            new("telegram", "left in period", data.Activity.Sum(day => day.TelegramUnsubscriptions)),
            new("both channels", "active", data.ActiveAudience)
        ];
    }

    private async Task<List<Figure>> BroadcastsAsync(int days, CancellationToken cancellationToken)
    {
        context.RequireRead("notifications");
        var data = await ToolCall.RunAsync(reporting.GetAdminBroadcastDashboardAsync(
            new AdminBroadcastDashboardQuery { Days = days, RecentLimit = 5 }, cancellationToken: cancellationToken));
        List<Figure> figures =
        [
            new("broadcasts", "total", data.TotalBroadcasts), new("broadcasts", "pending", data.PendingBroadcasts),
            new("broadcasts", "processing", data.ProcessingBroadcasts), new("broadcasts", "completed", data.CompletedBroadcasts),
            new("broadcasts", "failed", data.FailedBroadcasts), new("broadcasts", "scheduled", data.ScheduledBroadcasts),
            new("broadcasts", "in period", data.BroadcastsInPeriod), new("recipients", "total", data.TotalRecipients),
            new("recipients", "delivered", data.DeliveredRecipients), new("recipients", "failed", data.FailedRecipients)
        ];
        figures.AddRange(data.Channels.Select(item => new Figure("broadcasts per channel", item.Channel, item.BroadcastCount)));
        return figures;
    }

    private async Task<List<Figure>> LinksAsync(int days, CancellationToken token)
    {
        context.RequireRead("short_links");
        var data = await ToolCall.RunAsync(reporting.GetAdminShortLinkDashboardAsync(
            new AdminShortLinkDashboardQuery { Days = days, TopLimit = 10 }, cancellationToken: token));
        List<Figure> figures =
        [
            new("links", "total", data.TotalLinks), new("links", "active", data.ActiveLinks),
            new("links", "disabled", data.DisabledLinks), new("links", "expired", data.ExpiredLinks),
            new("links", "share button", data.SharedLinks), new("links", "password protected", data.ProtectedLinks),
            new("created", "in period", data.CreatedInPeriod), new("opens", "in period", data.OpensInPeriod),
            new("created", "previous period", data.PreviousTotals?.Created ?? 0),
            new("opens", "previous period", data.PreviousTotals?.Opens ?? 0)
        ];
        foreach (var (group, rows) in new[] { ("link", data.TopLinks), ("source", data.Sources),
            ("device", data.Devices), ("campaign", data.Campaigns), ("target", data.TargetTypes) })
            figures.AddRange(rows.Select(row => new Figure("opens by " + group, PersonalData.Redact(row.Label), row.Value)));
        return figures;
    }

    private ToolReference LinkReport() =>
        new(context.Pick("Báo cáo link rút gọn", "Short link report"), "/admin/reports/short-links", string.Empty);

    private ToolReference Dashboard() =>
        new(ToolText.Pick("Bảng điều khiển", "Dashboard", context.Culture), "/admin", string.Empty);
}
