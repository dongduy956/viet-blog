using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Contracts.Protos.Common;
using Contracts.Protos.Post;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Posts;

public sealed record PostItem(string Title, string Url, string Category, string PublishedAt, long Views);

[McpServerToolType]
public sealed class PostTools(PostGrpcService.PostGrpcServiceClient posts, IHttpContextAccessor accessor)
{
    private const string LimitDescription = "Number of posts to return, 1 to 10. Use 1 when the person asks for a single post.";
    private const string AllTime = "all";

    private CultureInfo Culture =>
        ToolText.CultureFor(accessor.HttpContext?.Request.Headers.AcceptLanguage.ToString());

    [McpServerTool(Name = "posts_most_viewed", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    // The Vietnamese words are what readers type; they help the model match a question to the right tool.
    [Description("Ranks posts by views. Use for questions about the most viewed, popular, hot, trending or most read posts " +
        "(\"nhiều view\", \"hot\", \"đọc nhiều\"). Do not use it to find posts about a topic.")]
    public async Task<ToolResult<PostItem>> MostViewedAsync(
        [Description("all = all time, use it when no time is mentioned; 24h = today (\"hôm nay\"); " +
            "7d = this week (\"tuần này\"); 30d = this month (\"tháng này\")")]
        [AllowedValues("all", "24h", "7d", "30d")]
        string period = AllTime,
        [Description(LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        if (period is not (AllTime or "24h" or "7d" or "30d"))
            throw new McpException("period must be all, 24h, 7d or 30d.");

        var culture = Culture;
        IReadOnlyList<PostItem> items;
        if (period == AllTime)
        {
            items = await ListAsync(new PublicPostParams { SortBy = "popular", Limit = Clamp(limit) }, cancellationToken);
        }
        else
        {
            var ranking = await CallAsync(
                () => posts.ListMostViewedPostsAsync(
                    new MostViewedPostsQuery { Period = period, Limit = Clamp(limit) }, cancellationToken: cancellationToken),
                response => response.Result);
            items = ranking.Posts.Select(post =>
                new PostItem(post.Title, UrlOf(post.Slug), post.CategoryName, LocalTime(post.PublishedAt), post.ViewCount)).ToList();
        }
        return WithReferences(items, item => ToolText.Views(item.Views, period, culture));
    }

    [McpServerTool(Name = "posts_latest", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Lists the most recently published posts, newest first. Use for questions about new or recent posts " +
        "(\"bài mới\", \"mới đăng\", \"gần đây\"). Do not use it for questions about views.")]
    public async Task<ToolResult<PostItem>> LatestAsync(
        [Description(LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        var culture = Culture;
        var items = await ListAsync(new PublicPostParams { Limit = Clamp(limit) }, cancellationToken);
        return WithReferences(items, item =>
            VietnamTime.Parse(item.PublishedAt) is { } date ? ToolText.Published(date, culture) : string.Empty);
    }

    [McpServerTool(Name = "posts_search", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Finds posts by keyword or topic. Use when the person names what the posts should be about " +
        "(\"tìm bài về ...\", \"bài nói về ...\").")]
    public async Task<ToolResult<PostItem>> SearchAsync(
        [Description("Only the main keywords, in the language the person used, without words such as \"find posts about\" or \"tìm bài về\"")] string keyword,
        [Description(LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(keyword)) throw new McpException("keyword must not be empty.");
        var culture = Culture;
        var items = await ListAsync(
            new PublicPostParams { Search = keyword.Trim(), Limit = Clamp(limit) }, cancellationToken);
        return WithReferences(items, item => ToolText.Views(item.Views, AllTime, culture));
    }

    private async Task<IReadOnlyList<PostItem>> ListAsync(PublicPostParams request, CancellationToken cancellationToken)
    {
        var catalog = await CallAsync(
            () => posts.ListPublicPostsAsync(request, cancellationToken: cancellationToken),
            response => response.Result);
        return catalog.Posts.Select(post => new PostItem(
            post.Title, UrlOf(post.Slug), post.Category?.Name ?? string.Empty, LocalTime(post.PublishedAt), post.ViewCount)).ToList();
    }

    private static async Task<T> CallAsync<T>(Func<AsyncUnaryCall<T>> call, Func<T, ResponseResult?> resultOf)
    {
        const string unavailable = "Post data is unavailable right now.";
        try
        {
            var response = await call();
            return resultOf(response) is { Success: false } ? throw new McpException(unavailable) : response;
        }
        catch (RpcException exception) when (exception.StatusCode != StatusCode.Cancelled)
        {
            throw new McpException(unavailable, exception);
        }
    }

    private static ToolResult<PostItem> WithReferences(IReadOnlyList<PostItem> items, Func<PostItem, string> detail) =>
        new(items, items.Select(item => new ToolReference(item.Title, item.Url, detail(item))).ToList());

    private static int Clamp(int limit) => Math.Clamp(limit, 1, 10);

    private static string LocalTime(string publishedAt) =>
        VietnamTime.Parse(publishedAt)?.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string UrlOf(string slug) => $"/posts/{Uri.EscapeDataString(slug)}";
}
