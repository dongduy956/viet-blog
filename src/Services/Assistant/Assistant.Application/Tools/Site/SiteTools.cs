using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Contracts.Protos.Auth;
using Contracts.Protos.Post;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Site;

public sealed record TopicItem(string Kind, string Name, string Url, string Parent, long Posts, long? Authors, string Description);

public sealed record SiteFigures(
    long Posts, long Authors, long AllTimeViews, int Categories, int Tags, int Series,
    long PostsLast24Hours, long PostsLast7Days, long PostsLast30Days, long PostsThisYear);

public sealed record SiteSetting(string Key, string Value, string Description);

[McpServerToolType]
public sealed class SiteTools(
    PostGrpcService.PostGrpcServiceClient posts,
    AuthGrpcService.AuthGrpcServiceClient auth,
    SiteLookup lookup,
    ToolContext context)
{
    private const int MaxCountedSeries = 30;

    [McpServerTool(Name = "topics_list", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Lists the categories, tags or series of the site with the number of published posts in each. Use when the person asks " +
        "which topics, categories (\"chuyên mục\", \"danh mục\"), tags (\"thẻ\") or series (\"chuỗi bài\") exist, how many there are, " +
        "or which one has the most posts.")]
    public async Task<ToolResult<TopicItem>> TopicsAsync(
        [Description("categories, tags or series")]
        [AllowedValues("categories", "tags", "series")]
        string kind = "categories",
        [Description("Number of items to return, 1 to 50")] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(kind, "kind", "categories", "tags", "series");
        var (items, total) = kind == "series"
            ? await SeriesAsync(cancellationToken)
            : Topics(await lookup.OverviewAsync(new(), cancellationToken), kind);
        var culture = context.Culture;
        var shown = items.OrderByDescending(item => item.Posts).Take(ToolInput.Limit(limit, 50)).ToList();
        return new(shown, shown.Where(item => item.Url.Length > 0).Select(item => new ToolReference(
            item.Name, item.Url, ToolText.Count(item.Posts, "bài viết", item.Posts == 1 ? "post" : "posts", culture))).ToList())
        {
            Total = total,
            Note = total > items.Count ? $"Posts were only counted for {items.Count} of {total} series." : null
        };
    }

    [McpServerTool(Name = "site_statistics", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Public totals of the whole site: number of published posts, authors, views, categories, tags and series, and how many " +
        "posts were published in the last 24 hours, 7 days, 30 days and this year. Use for \"how many posts does the site have\" " +
        "(\"có bao nhiêu bài viết\", \"bao nhiêu tác giả\"). For one topic use topics_list.")]
    public async Task<ToolResult<SiteFigures>> StatisticsAsync(CancellationToken cancellationToken = default)
    {
        var overview = await lookup.OverviewAsync(new(), cancellationToken);
        var series = await lookup.ListSeriesAsync(cancellationToken);
        long Facet(string key) => overview.Facets.FirstOrDefault(facet => facet.Key == key)?.PostCount ?? 0;
        return new([new SiteFigures(
            overview.TotalPosts, overview.TotalAuthors, overview.TotalViews, overview.Categories.Count, overview.Tags.Count,
            series.Series.Count, Facet("24h"), Facet("7d"), Facet("30d"), Facet("1y"))], []);
    }

    [McpServerTool(Name = "site_info", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("What the site publishes about itself: name, tagline, description and the official support, editorial and security " +
        "contact addresses. Use for \"what is this site\", \"trang này là gì\" and \"how do I contact you\" (\"liên hệ\", \"email hỗ trợ\").")]
    public async Task<ToolResult<SiteSetting>> InfoAsync(CancellationToken cancellationToken = default)
    {
        var catalog = await ToolCall.RunAsync(auth.ListPublicSettingsAsync(new SettingParams(), cancellationToken: cancellationToken));
        // These addresses are published on the contact page on purpose, so they are not hidden.
        return new(
            catalog.Settings.Select(setting => new SiteSetting(setting.Key, setting.Value, setting.Description)).ToList(),
            [new ToolReference(ToolText.Pick("Liên hệ", "Contact", context.Culture), "/lien-he", string.Empty)]);
    }

    private static (List<TopicItem> Items, int Total) Topics(ContentOverviewSummary overview, string kind)
    {
        if (kind == "tags")
            return (overview.Tags.Select(tag => new TopicItem(
                "tag", tag.Name, $"/tim-kiem?tag={Uri.EscapeDataString(tag.Slug)}", string.Empty, tag.PostCount, null, string.Empty)).ToList(),
                overview.Tags.Count);
        var names = overview.Categories.ToDictionary(category => category.Id, category => category.Name);
        return (overview.Categories.Select(category => new TopicItem(
            "category", category.Name, $"/categories/{Uri.EscapeDataString(category.Slug)}",
            names.GetValueOrDefault(category.ParentId, string.Empty), category.PostCount, category.AuthorCount, category.Description)).ToList(),
            overview.Categories.Count);
    }

    // The overview has no series figures, and the site has no page for a series.
    private async Task<(List<TopicItem> Items, int Total)> SeriesAsync(CancellationToken cancellationToken)
    {
        var catalog = await lookup.ListSeriesAsync(cancellationToken);
        var items = await Task.WhenAll(catalog.Series.Take(MaxCountedSeries).Select(async series =>
        {
            var found = await ToolCall.RunAsync(posts.ListPublicPostsAsync(
                new PublicPostParams { SeriesId = series.Id, Limit = 1 }, cancellationToken: cancellationToken));
            return new TopicItem("series", series.Title, string.Empty, string.Empty, found.TotalCount, null, series.Description);
        }));
        return (items.ToList(), catalog.Series.Count);
    }
}
