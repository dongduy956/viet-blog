using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using Contracts.Common;
using Contracts.Protos.Reporting;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Interfaces;

namespace Reporting.Application.Services;

/// <summary>
/// One total for any period, optionally split by time, post, author, category, tag, status, role, type or channel.
/// </summary>
public sealed class MetricReportService(IReportingUnitOfWork unitOfWork, ICurrentUser currentUser)
{
    private const int MaxDays = 366;
    private static readonly string[] TimeGroups = ["none", "day", "month", "year"];
    private static readonly string[] PostGroups = ["post", "author", "category", "tag"];

    private static readonly Dictionary<string, Definition> Metrics = new()
    {
        ["posts_published"] = new("posts:1", [.. PostGroups, "status"], FiltersByPost: true),
        ["posts_created"] = new("posts:1", [.. PostGroups, "status"], FiltersByPost: true),
        ["views"] = new("posts:1", PostGroups, FiltersByPost: true),
        ["comments"] = new("comments:1", [.. PostGroups, "status"], FiltersByPost: true),
        ["users_registered"] = new("users:1", ["status", "role"]),
        ["users_logged_in"] = new("users:1", ["status", "role"]),
        ["short_links_created"] = new("short_links:1", ["link", "type", "origin", "status", "campaign", "password"]),
        ["short_link_clicks"] = new("short_links:1", ["link", "type", "origin", "status", "campaign", "password", "source", "device"]),
        ["media_files"] = new("media:1", ["type"]),
        ["media_bytes"] = new("media:1", ["type"]),
        ["newsletter_subscribed"] = new("notifications:1", ["status"]),
        ["newsletter_unsubscribed"] = new("notifications:1", []),
        ["telegram_subscribed"] = new("notifications:1", ["status"]),
        ["telegram_unsubscribed"] = new("notifications:1", []),
        ["broadcasts"] = new("notifications:1", ["status", "channel"]),
        ["broadcast_recipients"] = new("notifications:1", ["status", "channel"])
    };

    public async Task<ServiceResult<MetricReport>> GetAsync(
        MetricReportQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!Metrics.TryGetValue(request.Metric, out var metric))
            return Invalid($"Metric must be one of: {string.Join(", ", Metrics.Keys)}.", "metric");
        if (!currentUser.HasPermission(metric.Permission))
            return ServiceResult<MetricReport>.Failure(
                ServiceError.Forbidden($"Permission {metric.Permission} is required for {request.Metric}."));

        var groupBy = request.GroupBy.Length == 0 ? "none" : request.GroupBy;
        string[] groups = [.. TimeGroups, .. metric.Groups];
        if (!groups.Contains(groupBy))
            return Invalid($"{request.Metric} can be grouped by: {string.Join(", ", groups)}.", "groupBy");
        // Same rule as the admin dashboard: figures per person need access to the accounts.
        if (groupBy == "author" && !currentUser.HasPermission("users:1"))
            return ServiceResult<MetricReport>.Failure(
                ServiceError.Forbidden("Permission users:1 is required to group by author."));
        if (!metric.FiltersByPost && (request.PostId > 0 || request.AuthorId > 0 || request.CategoryId > 0))
            return Invalid($"{request.Metric} cannot be filtered by post, author or category.", "metric");
        if (request.Status.Length > 0 && !metric.Groups.Contains("status"))
            return Invalid($"{request.Metric} cannot be filtered by status.", "status");

        if (request.ShortLinkCode.Length > 0 && !metric.Groups.Contains("link"))
            return Invalid("Only short link metrics support a code filter.", "shortLinkCode");
        if (metric.Groups.Contains("link") && request.Status is not ("" or "disabled" or "expired" or "active"))
            return Invalid("Use active, disabled or expired.", "status");

        var now = DateTime.UtcNow;
        var from = request.From?.ToDateTime();
        var to = request.To?.ToDateTime();
        if (from > now)
            return Invalid("The start is in the future.", "from");
        if (from >= to)
            return Invalid("The start must be before the end.", "from");
        if (groupBy == "day" && (from == null || ((to ?? now) - from.Value).TotalDays > MaxDays))
            return Invalid($"Grouping by day needs a start and at most {MaxDays} days. Group by month instead.", "groupBy");

        var facts = Facts(request);
        if (from != null) facts = facts.Where(fact => fact.At >= from);
        if (to != null) facts = facts.Where(fact => fact.At < to);
        if (request.Status.Length > 0) facts = facts.Where(fact => fact.Status == request.Status);

        var report = new MetricReport
        {
            Total = await facts.SumAsync(fact => (long?)fact.Value, cancellationToken) ?? 0
        };
        if (groupBy == "none")
            return ServiceResult<MetricReport>.Success(report);

        var rows = await GroupAsync(facts, groupBy, cancellationToken);
        var isTime = TimeGroups.Contains(groupBy);
        var ordered = isTime
            ? rows.OrderBy(row => row.Key, StringComparer.Ordinal)
            : rows.OrderByDescending(row => row.Value).ThenBy(row => row.Label, StringComparer.Ordinal);
        report.GroupCount = rows.Count;
        report.Rows.AddRange(ordered.Take(isTime ? MaxDays + 1 : Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100)));
        return ServiceResult<MetricReport>.Success(report);
    }

    private IQueryable<Fact> Facts(MetricReportQuery request)
    {
        if (request.Metric is "short_link_clicks" or "short_links_created")
        {
            var links = unitOfWork.ShortLinks.Query().AsNoTracking();
            if (request.ShortLinkCode.Length > 0)
            {
                var code = request.ShortLinkCode.Trim().ToLowerInvariant();
                links = links.Where(link => link.Code == code);
            }
            var now = DateTime.UtcNow;
            if (request.Metric == "short_links_created")
                return links.Select(link => new Fact
                {
                    At = link.CreatedAt, Value = 1, Code = link.Code, Kind = link.TargetType,
                    Origin = link.IsShared ? "share" : "admin", Campaign = link.UtmCampaign,
                    Protection = link.HasPassword ? "protected" : "public",
                    Status = !link.IsActive ? "disabled" : link.ExpiresAt <= now ? "expired" : "active"
                });
            return unitOfWork.ShortLinkClicks.Query().AsNoTracking()
                .Join(links, click => click.LinkId, link => link.Id, (click, link) => new Fact
                {
                    At = click.DayStartUtc, Value = click.Clicks, Code = link.Code, Kind = link.TargetType,
                    Origin = link.IsShared ? "share" : "admin", Campaign = link.UtmCampaign,
                    Protection = link.HasPassword ? "protected" : "public",
                    Status = !link.IsActive ? "disabled" : link.ExpiresAt <= now ? "expired" : "active",
                    Source = click.Source, Device = click.Device
                });
        }
        var posts = unitOfWork.Posts.Query().AsNoTracking();
        if (request.PostId > 0) posts = posts.Where(post => post.Id == request.PostId);
        if (request.AuthorId > 0) posts = posts.Where(post => post.AuthorId == request.AuthorId);
        if (request.CategoryId > 0)
        {
            // category_ids also holds the parent, so a parent category includes its children.
            var categoryId = JsonSerializer.Serialize(new[] { request.CategoryId });
            posts = posts.Where(post => post.CategoryId == request.CategoryId ||
                EF.Functions.JsonContains(post.CategoryIdsJson, categoryId));
        }

        var users = unitOfWork.Users.Query().AsNoTracking();
        var newsletter = unitOfWork.NewsletterSubscriptions.Query().AsNoTracking();
        var telegram = unitOfWork.TelegramSubscriptions.Query().AsNoTracking();
        return request.Metric switch
        {
            "posts_published" => posts
                .Where(post => post.Status == "published" && post.PublishedAt != null && post.PublishedAt <= DateTime.UtcNow)
                .Select(post => new Fact
                {
                    At = post.PublishedAt!.Value, Value = 1, Status = post.Status, PostId = post.Id,
                    AuthorId = post.AuthorId, CategoryId = post.CategoryId ?? 0, Names = post.AllTagIdsJson
                }),
            "posts_created" => posts.Select(post => new Fact
            {
                At = post.CreatedAt, Value = 1, Status = post.Status, PostId = post.Id,
                AuthorId = post.AuthorId, CategoryId = post.CategoryId ?? 0, Names = post.AllTagIdsJson
            }),
            "views" => unitOfWork.PostViews.Query().AsNoTracking()
                .Join(posts, view => view.PostId, post => post.Id, (view, post) => new Fact
                {
                    At = view.ViewedAt, Value = 1, Status = "", PostId = post.Id,
                    AuthorId = post.AuthorId, CategoryId = post.CategoryId ?? 0, Names = post.AllTagIdsJson
                }),
            "comments" => unitOfWork.Comments.Query().AsNoTracking()
                .Join(posts, comment => comment.PostId, post => post.Id, (comment, post) => new Fact
                {
                    At = comment.CreatedAt, Value = 1, Status = comment.Status, PostId = post.Id,
                    AuthorId = post.AuthorId, CategoryId = post.CategoryId ?? 0, Names = post.AllTagIdsJson
                }),
            "users_registered" => users.Select(user => new Fact
            {
                At = user.CreatedAt, Value = 1, Status = user.IsActive ? "active" : "inactive", Names = user.RoleNamesJson
            }),
            "users_logged_in" => users.Where(user => user.LastLoginAt != null).Select(user => new Fact
            {
                At = user.LastLoginAt!.Value, Value = 1, Status = user.IsActive ? "active" : "inactive", Names = user.RoleNamesJson
            }),
            "media_files" => unitOfWork.MediaFiles.Query().AsNoTracking()
                .Select(file => new Fact { At = file.CreatedAt, Value = 1, Kind = file.MimeType }),
            "media_bytes" => unitOfWork.MediaFiles.Query().AsNoTracking()
                .Select(file => new Fact { At = file.CreatedAt, Value = file.FileSize, Kind = file.MimeType }),
            "newsletter_subscribed" => newsletter.Select(item => new Fact
            {
                At = item.SubscribedAt, Value = 1, Status = item.IsActive ? "active" : "inactive"
            }),
            "newsletter_unsubscribed" => newsletter.Where(item => item.UnsubscribedAt != null)
                .Select(item => new Fact { At = item.UnsubscribedAt!.Value, Value = 1 }),
            "telegram_subscribed" => telegram.Select(item => new Fact
            {
                At = item.SubscribedAt, Value = 1, Status = item.IsActive ? "active" : "inactive"
            }),
            "telegram_unsubscribed" => telegram.Where(item => item.UnsubscribedAt != null)
                .Select(item => new Fact { At = item.UnsubscribedAt!.Value, Value = 1 }),
            "broadcasts" => unitOfWork.BroadcastJobs.Query().AsNoTracking()
                .Select(job => new Fact { At = job.CreatedAt, Value = 1, Status = job.Status, Kind = job.Channel }),
            "broadcast_recipients" => unitOfWork.BroadcastJobs.Query().AsNoTracking()
                .Select(job => new Fact { At = job.CreatedAt, Value = job.RecipientCount, Status = job.Status, Kind = job.Channel }),
            _ => throw new InvalidOperationException($"Metric {request.Metric} has no query.")
        };
    }

    private async Task<List<MetricReportRow>> GroupAsync(
        IQueryable<Fact> facts, string groupBy, CancellationToken cancellationToken)
    {
        switch (groupBy)
        {
            case "day" or "month" or "year":
                var format = groupBy switch { "day" => "yyyy-MM-dd", "month" => "yyyy-MM", _ => "yyyy" };
                var days = await CountAsync(facts, fact => fact.At.AddHours(ReportPeriod.OffsetHours).Date, cancellationToken);
                return Merge(days.Select(day => (day.Key.ToString(format, CultureInfo.InvariantCulture), day.Value)));
            case "link" or "origin" or "campaign" or "password" or "source" or "device":
                Expression<Func<Fact, string>> field = groupBy switch
                {
                    "link" => fact => fact.Code,
                    "origin" => fact => fact.Origin,
                    "campaign" => fact => fact.Campaign == "" ? "(none)" : fact.Campaign,
                    "password" => fact => fact.Protection,
                    "source" => fact => fact.Source,
                    _ => fact => fact.Device
                };
                return Merge((await CountAsync(facts, field, cancellationToken)).Select(row => (row.Key, row.Value)));
            case "status":
                return Merge((await CountAsync(facts, fact => fact.Status, cancellationToken)).Select(row => (row.Key, row.Value)));
            case "type" or "channel":
                return Merge((await CountAsync(facts, fact => fact.Kind, cancellationToken)).Select(row => (row.Key, row.Value)));
            case "role":
                var roles = await CountAsync(facts, fact => fact.Names, cancellationToken);
                return Merge(roles.SelectMany(row => Values<string>(row.Key).DefaultIfEmpty("No role")
                    .Select(name => (name, row.Value))));
            case "post":
                return await LabelAsync(await CountAsync(facts, fact => fact.PostId, cancellationToken),
                    ids => unitOfWork.Posts.Query().AsNoTracking().Where(post => ids.Contains(post.Id))
                        .ToDictionaryAsync(post => post.Id, post => post.Title, cancellationToken));
            case "author":
                return await LabelAsync(await CountAsync(facts, fact => fact.AuthorId, cancellationToken),
                    ids => unitOfWork.Users.Query().AsNoTracking().Where(user => ids.Contains(user.Id))
                        .ToDictionaryAsync(user => user.Id,
                            user => user.DisplayName == "" ? user.Username : user.DisplayName, cancellationToken));
            case "category":
                return await LabelAsync(await CountAsync(facts, fact => fact.CategoryId, cancellationToken),
                    ids => unitOfWork.Categories.Query().AsNoTracking().Where(category => ids.Contains(category.Id))
                        .ToDictionaryAsync(category => category.Id, category => category.Name, cancellationToken));
            default:
                var tags = (await CountAsync(facts, fact => fact.Names, cancellationToken))
                    .SelectMany(row => Values<long>(row.Key).Distinct().DefaultIfEmpty(0).Select(id => (Id: id, row.Value)))
                    .GroupBy(row => row.Id).ToDictionary(group => group.Key, group => group.Sum(row => row.Value));
                return await LabelAsync(tags, ids => unitOfWork.Tags.Query().AsNoTracking().Where(tag => ids.Contains(tag.Id))
                    .ToDictionaryAsync(tag => tag.Id, tag => tag.Name, cancellationToken));
        }
    }

    private static Task<Dictionary<TKey, long>> CountAsync<TKey>(
        IQueryable<Fact> facts, Expression<Func<Fact, TKey>> key, CancellationToken cancellationToken) where TKey : notnull =>
        facts.GroupBy(key)
            .Select(group => new { group.Key, Value = group.Sum(fact => fact.Value) })
            .ToDictionaryAsync(group => group.Key, group => group.Value, cancellationToken);

    private static List<MetricReportRow> Merge(IEnumerable<(string Key, long Value)> values) => values
        .GroupBy(value => value.Key)
        .Select(group => new MetricReportRow { Key = group.Key, Label = group.Key, Value = group.Sum(value => value.Value) })
        .ToList();

    private static async Task<List<MetricReportRow>> LabelAsync(
        Dictionary<long, long> values, Func<long[], Task<Dictionary<long, string>>> loadLabels)
    {
        var labels = await loadLabels([.. values.Keys]);
        return values.Select(value => new MetricReportRow
        {
            Key = value.Key.ToString(CultureInfo.InvariantCulture),
            Label = value.Key == 0 ? "None" : labels.GetValueOrDefault(value.Key) ?? "Deleted",
            Value = value.Value
        }).ToList();
    }

    private static T[] Values<T>(string json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<T[]>(json, JsonSerializerOptions.Web) ?? [];

    private static ServiceResult<MetricReport> Invalid(string message, string target) =>
        ServiceResult<MetricReport>.Failure(ServiceError.Validation(message, target, "invalid_report"));

    private sealed record Definition(string Permission, string[] Groups, bool FiltersByPost = false);

    private sealed class Fact
    {
        public DateTime At { get; init; }
        public long Value { get; init; }
        public string Status { get; init; } = "";
        public string Code { get; init; } = "";
        public string Origin { get; init; } = "";
        public string Campaign { get; init; } = "";
        public string Protection { get; init; } = "";
        public string Source { get; init; } = "";
        public string Device { get; init; } = "";
        // File type, link target type or broadcast channel.
        public string Kind { get; init; } = "";
        // JSON array: tag ids for posts, role names for users.
        public string Names { get; init; } = "";
        public long PostId { get; init; }
        public long AuthorId { get; init; }
        public long CategoryId { get; init; }
    }
}
