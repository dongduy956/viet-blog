using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Contracts.Protos.Post;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Admin;

public sealed record LinkInfo(string Code, string Path, string TargetType, string Target, bool Available, string Status,
    bool Shared, bool HasPassword, string ExpiresAt, string Note, string Campaign, string Source, string Medium,
    long Opens, string LastOpened, string CreatedAt);
public sealed record LinkBreakdown(string Group, string Name, long Opens);

[McpServerToolType]
public sealed class ShortLinkTools(ShortLinkGrpcService.ShortLinkGrpcServiceClient links, ToolContext context)
{
    [McpServerTool(Name = "admin_short_links", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("short_links", 1)]
    [Description("Find short links (tìm link rút gọn), their destination, status, expiry, UTM and all-time opens. Use code for one exact link, including a just-created one. For a date range use admin_report.")]
    public async Task<ToolResult<LinkInfo>> ListAsync(
        [Description("One exact code or /s/code URL. Use alone.")] string? code = null,
        [Description("Part of code, destination, note or campaign.")] string? search = null,
        [Description("Current link status.")] [AllowedValues("active", "disabled", "expired")] string? status = null,
        [Description("Kind of destination.")] [AllowedValues("url", "post", "author")] string? targetType = null,
        [Description("Admin-created or share-button links.")] [AllowedValues("admin", "share")] string? origin = null,
        [Description("Filter by whether a password is required.")] bool? hasPassword = null,
        [Description("Newest first or most opens first.")] [AllowedValues("newest", "clicks")] string sort = "newest",
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var query = new ShortLinkParams
        {
            Search = search?.Trim() ?? "", Status = status ?? "", TargetType = targetType ?? "", Origin = origin ?? "",
            Sort = sort, Limit = ToolInput.Limit(limit)
        };
        if (hasPassword.HasValue) query.HasPassword = hasPassword.Value;
        ShortLinkCatalog page;
        if (!string.IsNullOrWhiteSpace(code))
        {
            if (query.Search.Length + query.Status.Length + query.TargetType.Length + query.Origin.Length > 0 || hasPassword != null)
                throw new McpException("Use code alone, or use search with filters.");
            page = new ShortLinkCatalog { Links = { await FindAsync(links, code, cancellationToken) } };
        }
        else page = await ToolCall.RunAsync(links.ListShortLinksAsync(query, cancellationToken: cancellationToken));

        return new(page.Links.Select(item => new LinkInfo(
            PersonalData.Redact(item.Code), PersonalData.Redact("/s/" + item.Code), PersonalData.Redact(item.TargetType),
            PersonalData.Redact(item.TargetType == "url" ? item.TargetUrl.Split('?', '#')[0] : item.TargetLabel, 250),
            item.TargetAvailable, item.Status, item.IsShared, item.HasPassword, item.ExpiresAt, PersonalData.Redact(item.Note),
            PersonalData.Redact(item.UtmCampaign), PersonalData.Redact(item.UtmSource), PersonalData.Redact(item.UtmMedium),
            item.ClickCount, item.LastClickedAt, item.CreatedAt)).ToList(), page.Links.Take(5).Select(Reference).ToList())
        {
            Note = page.After.Length > 0 ? "More links match. Narrow the search." : null
        };
    }

    [McpServerTool(Name = "admin_short_link_stats", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("short_links", 1)]
    [Description("Opens of ONE short link by day, referral source and device (lượt mở link, nguồn truy cập, thiết bị). Counts opens, not unique people.")]
    public async Task<ToolResult<LinkBreakdown>> StatsAsync(
        [Description("Exact short code or full /s/code URL.")] string code,
        [Description("7, 30 or 90 Vietnam calendar days.")] int days = 30,
        CancellationToken cancellationToken = default)
    {
        if (days is not (7 or 30 or 90)) throw new McpException("Use 7, 30 or 90 days.");
        var link = await FindAsync(links, code, cancellationToken);
        var stats = await ToolCall.RunAsync(links.GetShortLinkStatsAsync(
            new ShortLinkStatsQuery { Id = link.Id, Days = days }, cancellationToken: cancellationToken));
        return new([
            new("total", "all time", stats.Link.ClickCount),
            new("total", "period", stats.PeriodClicks),
            .. stats.Activity.Select(d => new LinkBreakdown("day", d.Date, d.Clicks)),
            .. stats.Sources.Select(d => new LinkBreakdown("source", PersonalData.Redact(d.Name), d.Clicks)),
            .. stats.Devices.Select(d => new LinkBreakdown("device", PersonalData.Redact(d.Name), d.Clicks))
        ], [Reference(link)]) { Total = stats.PeriodClicks };
    }

    internal static async Task<ShortLinkRecord> FindAsync(ShortLinkGrpcService.ShortLinkGrpcServiceClient client,
        string input, CancellationToken cancellationToken)
    {
        var code = ToolInput.Required(input, "code", 2048).Split('?', '#')[0].TrimEnd('/');
        if (Uri.TryCreate(code, UriKind.Absolute, out var uri)) code = uri.AbsolutePath;
        if (code.StartsWith("/s/", StringComparison.OrdinalIgnoreCase)) code = code[3..];
        if (code.Contains('/') || code.Length is 0 or > 50) throw new McpException("Give the exact short link code or /s/code.");
        return (await ToolCall.RunAsync(client.GetShortLinkAsync(
            new ShortLinkLookup { Code = code.ToLowerInvariant() }, cancellationToken: cancellationToken))).Link;
    }

    private ToolReference Reference(ShortLinkRecord link) =>
        new(PersonalData.Redact("/s/" + link.Code), $"/admin/short-links/{link.Id}", context.Pick("Số liệu link", "Link statistics"));
}
