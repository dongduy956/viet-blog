using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Contracts.Protos.Post;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Posts;

public sealed record PostItem(string Title, string Url, string Category, string PublishedAt, long Views);

public sealed record DiscussedPost(string Title, string Url, string Category, string PublishedAt, long Count);

public sealed record PostDetailItem(
    string Title, string Url, string Author, string Category, IReadOnlyList<string> Tags, IReadOnlyList<string> Series,
    string PublishedAt, string UpdatedAt, long ReadingMinutes, long Views, long Saves, long Comments, bool Featured,
    string Summary, string Content);

public sealed record CommentItem(string Author, string Text, string WrittenAt, bool IsReply);

[McpServerToolType]
public sealed class PostTools(PostGrpcService.PostGrpcServiceClient posts, SiteLookup lookup, ToolContext context)
{
    private const string LimitDescription = "Number of posts to return, 1 to 10. Use 1 when the person asks for a single post.";
    private const string PostDescription = "Title, slug or link of the post. Part of the title is enough.";
    private const string AllTime = "all";
    private const int MaxContentLength = 6000;
    private const string PeriodDescription = "all = all time, use it when no time is mentioned; 24h = last 24 hours (\"hôm nay\"); " +
        "7d = last 7 days (\"tuần này\"); 30d = last 30 days (\"tháng này\")";

    [McpServerTool(Name = "posts_most_viewed", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    // The Vietnamese words are what readers type; they help the model match a question to the right tool.
    [Description("Ranks posts by views. Use for questions about the most viewed, popular, hot, trending or most read posts " +
        "(\"nhiều view\", \"hot\", \"đọc nhiều\"). Do not use it to find posts about a topic.")]
    public async Task<ToolResult<PostItem>> MostViewedAsync(
        [Description(PeriodDescription)]
        [AllowedValues("all", "24h", "7d", "30d")]
        string period = AllTime,
        [Description(LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(period, "period", AllTime, "24h", "7d", "30d");
        var culture = context.Culture;
        if (period == AllTime)
            return await ListAsync(new PublicPostParams { SortBy = "popular", Limit = Clamp(limit) },
                item => ToolText.Views(item.Views, period, culture), cancellationToken);

        var ranking = await ToolCall.RunAsync(posts.ListMostViewedPostsAsync(
            new MostViewedPostsQuery { Period = period, Limit = Clamp(limit) }, cancellationToken: cancellationToken));
        return WithReferences(ranking.Posts.Select(post => new PostItem(
                post.Title, SiteLookup.PostUrl(post.Slug), post.CategoryName, VietnamTime.Text(post.PublishedAt), post.ViewCount)).ToList(),
            item => ToolText.Views(item.Views, period, culture)) with { Note = Window(period) };
    }

    [McpServerTool(Name = "posts_most_discussed", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Ranks posts by number of comments or by number of saves. Use for the most commented, most discussed " +
        "(\"nhiều bình luận\", \"sôi nổi\") or most saved, bookmarked posts (\"được lưu nhiều\").")]
    public async Task<ToolResult<DiscussedPost>> MostDiscussedAsync(
        [Description("comments = most commented; saves = most saved")]
        [AllowedValues("comments", "saves")]
        string metric = "comments",
        [Description(PeriodDescription)]
        [AllowedValues("all", "24h", "7d", "30d")]
        string period = AllTime,
        [Description(LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(metric, "metric", "comments", "saves");
        ToolInput.OneOf(period, "period", AllTime, "24h", "7d", "30d");
        var culture = context.Culture;
        var ranking = await ToolCall.RunAsync(posts.ListMostViewedPostsAsync(
            new MostViewedPostsQuery { Period = period, Metric = metric, Limit = Clamp(limit) }, cancellationToken: cancellationToken));
        var items = ranking.Posts.Select(post => new DiscussedPost(
            post.Title, SiteLookup.PostUrl(post.Slug), post.CategoryName, VietnamTime.Text(post.PublishedAt), post.ViewCount)).ToList();
        return new(items, items.Select(item => new ToolReference(item.Title, item.Url, metric == "saves"
            ? ToolText.Count(item.Count, "lượt lưu", item.Count == 1 ? "save" : "saves", culture)
            : ToolText.Count(item.Count, "bình luận", item.Count == 1 ? "comment" : "comments", culture))).ToList())
        {
            Note = Window(period)
        };
    }

    [McpServerTool(Name = "posts_latest", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Lists the most recently published posts, newest first. Use for questions about new or recent posts " +
        "(\"bài mới\", \"mới đăng\", \"gần đây\"). Do not use it for questions about views, a topic or an author.")]
    public Task<ToolResult<PostItem>> LatestAsync(
        [Description(LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default) =>
        ListAsync(new PublicPostParams { Limit = Clamp(limit) }, PublishedLabel(context.Culture), cancellationToken);

    [McpServerTool(Name = "posts_search", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Finds published posts by keyword, or by category, tag, series, author, reading time, publish date or featured flag. " +
        "Use when the person names what the posts should be about (\"tìm bài về ...\", \"bài nói về ...\") or who or what group they " +
        "belong to (\"bài của ...\", \"bài trong mục ...\", \"series ...\", \"bài nổi bật\", \"bài đọc nhanh\"). total tells how many match.")]
    public async Task<ToolResult<PostItem>> SearchAsync(
        [Description("Only the main keywords, in the language the person used, without words such as \"find posts about\" or \"tìm bài về\"")]
        string? keyword = null,
        [Description("Category name, only when the person says category, section, chuyên mục or danh mục")] string? category = null,
        [Description("Tag name, only when the person says tag, thẻ or writes #name")] string? tag = null,
        [Description("Series name, only when the person says series, chuỗi bài or loạt bài")] string? series = null,
        [Description("Author name, when the person wants posts written by somebody")] string? author = null,
        [Description("any; short = under 5 minutes; medium = 5 to 10 minutes; long = over 10 minutes")]
        [AllowedValues("any", "short", "medium", "long")]
        string readingTime = "any",
        [Description("any; 24h = last 24 hours; 7d = last 7 days; 30d = last 30 days; 1y = this calendar year")]
        [AllowedValues("any", "24h", "7d", "30d", "1y")]
        string publishedWithin = "any",
        [Description("true for featured posts only (\"nổi bật\")")] bool featured = false,
        [Description("newest, oldest, popular = most viewed, shortest = shortest reading time")]
        [AllowedValues("newest", "oldest", "popular", "shortest")]
        string sort = "newest",
        [Description(LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(readingTime, "readingTime", "any", "short", "medium", "long");
        ToolInput.OneOf(publishedWithin, "publishedWithin", "any", "24h", "7d", "30d", "1y");
        ToolInput.OneOf(sort, "sort", "newest", "oldest", "popular", "shortest");
        var request = new PublicPostParams
        {
            Search = keyword?.Trim() ?? string.Empty,
            PublishedSince = publishedWithin == "any" ? string.Empty : publishedWithin,
            SortBy = sort switch { "newest" => string.Empty, "shortest" => "reading-time", _ => sort },
            Limit = Clamp(limit)
        };
        if (readingTime != "any")
            request.ReadingTimeRanges.Add(readingTime switch { "short" => "<5", "medium" => "5-10", _ => ">10" });
        if (featured) request.IsFeatured = true;
        var (inCategory, withTag, inSeries, by) = (
            string.IsNullOrWhiteSpace(category) ? null : await lookup.CategoryAsync(category, cancellationToken),
            string.IsNullOrWhiteSpace(tag) ? null : await lookup.TagAsync(tag, cancellationToken),
            string.IsNullOrWhiteSpace(series) ? null : await lookup.SeriesAsync(series, cancellationToken),
            string.IsNullOrWhiteSpace(author) ? null : await lookup.AuthorAsync(author, cancellationToken));
        request.CategorySlug = inCategory?.Slug ?? string.Empty;
        request.TagSlug = withTag?.Slug ?? string.Empty;
        request.SeriesId = inSeries?.Id ?? 0;
        request.AuthorId = by?.Id ?? 0;
        if (request.Equals(new PublicPostParams { SortBy = request.SortBy, Limit = request.Limit }))
            throw new McpException("Give a keyword or at least one filter.");

        var culture = context.Culture;
        return (await ListAsync(request, sort == "newest" && request.Search.Length == 0
            ? PublishedLabel(culture)
            : item => ToolText.Views(item.Views, AllTime, culture), cancellationToken)) with
        {
            Note = ToolText.Notes(
                ToolText.Filters(("category", inCategory?.Name), ("tag", withTag?.Name), ("series", inSeries?.Title),
                    ("author", by == null ? null : SiteLookup.NameOf(by))),
                publishedWithin == "1y" ? null : Window(publishedWithin))
        };
    }

    [McpServerTool(Name = "posts_detail", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Everything about one published post: author, category, tags, series, dates, reading time, views, saves, number of " +
        "comments, summary and the text itself. Use when the person asks about a specific post: what it says, a summary " +
        "(\"tóm tắt\"), who wrote it, when, how long it takes to read or how many views it has.")]
    public async Task<ToolResult<PostDetailItem>> DetailAsync(
        [Description(PostDescription)] string post,
        CancellationToken cancellationToken = default)
    {
        var found = await lookup.PostAsync(post, cancellationToken);
        var author = lookup.NamesAsync([found.AuthorId], cancellationToken);
        var comments = ToolCall.RunAsync(posts.ListCommentsAsync(
            new CommentParams { PostId = found.Id, Limit = 1 }, cancellationToken: cancellationToken));
        var text = PersonalData.RedactPost(PostText.Plain(found.Content), MaxContentLength);
        var item = new PostDetailItem(
            found.Title, SiteLookup.PostUrl(found.Slug), (await author).GetValueOrDefault(found.AuthorId, string.Empty),
            found.Category?.Name ?? string.Empty, found.Tags.Select(tag => tag.Name).ToList(), found.Series.Select(entry => entry.Title).ToList(),
            VietnamTime.Text(found.PublishedAt), VietnamTime.Text(found.UpdatedAt), found.ReadingTimeMinutes, found.ViewCount,
            found.SaveCount, (await comments).TotalCount, found.IsFeatured, PersonalData.RedactPost(found.Summary), text);
        return new([item], [new ToolReference(item.Title, item.Url, ToolText.Views(item.Views, AllTime, context.Culture))])
        {
            Note = text.EndsWith('…') ? "content holds only the beginning of a long post." : null
        };
    }

    [McpServerTool(Name = "posts_comments", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Reads the public comments under one post, newest first. Use when the person asks what readers say about a post " +
        "(\"mọi người bình luận gì\"). total is the number of comments.")]
    public async Task<ToolResult<CommentItem>> CommentsAsync(
        [Description(PostDescription)] string post,
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var found = await lookup.PostAsync(post, cancellationToken);
        var catalog = await ToolCall.RunAsync(posts.ListCommentsAsync(
            new CommentParams { PostId = found.Id, Limit = ToolInput.Limit(limit), NewestFirst = true }, cancellationToken: cancellationToken));
        var authorOf = await lookup.CommentAuthorsAsync(catalog.Comments, cancellationToken);
        return new(
            catalog.Comments.Select(comment => new CommentItem(
                authorOf(comment), PersonalData.Redact(comment.Content, 500),
                VietnamTime.Text(comment.CreatedAt), comment.ParentId > 0)).ToList(),
            [new ToolReference(found.Title, SiteLookup.PostUrl(found.Slug), ToolText.Count(
                catalog.TotalCount, "bình luận", catalog.TotalCount == 1 ? "comment" : "comments", context.Culture))])
        {
            Total = catalog.TotalCount
        };
    }

    private async Task<ToolResult<PostItem>> ListAsync(
        PublicPostParams request, Func<PostItem, string> detail, CancellationToken cancellationToken)
    {
        var catalog = await ToolCall.RunAsync(posts.ListPublicPostsAsync(request, cancellationToken: cancellationToken));
        return WithReferences(catalog.Posts.Select(ToItem).ToList(), detail) with { Total = catalog.TotalCount };
    }

    internal static PostItem ToItem(PostDto post) => new(
        post.Title, SiteLookup.PostUrl(post.Slug), post.Category?.Name ?? string.Empty, VietnamTime.Text(post.PublishedAt), post.ViewCount);

    internal static Func<PostItem, string> PublishedLabel(CultureInfo culture) => item =>
        VietnamTime.Parse(item.PublishedAt) is { } date ? ToolText.Published(date, culture) : string.Empty;

    private static ToolResult<PostItem> WithReferences(IReadOnlyList<PostItem> items, Func<PostItem, string> detail) =>
        new(items, items.Select(item => new ToolReference(item.Title, item.Url, detail(item))).ToList());

    // People say "this month" and get a rolling window, so the answer must be able to say which days were counted.
    private static string? Window(string period) => period switch
    {
        "24h" => "Covers the last 24 hours, not the calendar day.",
        "7d" => "Covers the last 7 days, not the calendar week.",
        "30d" => "Covers the last 30 days, not the calendar month.",
        _ => null
    };

    private static int Clamp(int limit) => ToolInput.Limit(limit, 10);
}
