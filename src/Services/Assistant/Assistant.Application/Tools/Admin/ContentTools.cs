using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Contracts.Protos.Media;
using Contracts.Protos.Post;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Admin;

public sealed record StaffPost(
    string Title, string Url, string Status, string Author, string Category, IReadOnlyList<string> Tags, string Summary, bool Featured,
    string CreatedAt, string PublishedAt, string UpdatedAt, long Views, long Saves);

public sealed record StaffComment(
    string Author, string Text, string Status, string Post, string PostUrl, string ReplyTo, string WrittenAt);

public sealed record TaxonomyItem(string Name, string Slug, string Parent, bool Active, string Description, string CreatedAt);

public sealed record MediaItem(
    string Name, string Type, long Bytes, string Size, string Dimensions, bool HasAlternativeText, string UploadedBy, string UploadedAt);

[McpServerToolType]
public sealed class ContentTools(
    PostGrpcService.PostGrpcServiceClient posts,
    CategoryGrpcService.CategoryGrpcServiceClient categories,
    TagGrpcService.TagGrpcServiceClient tags,
    SeriesGrpcService.SeriesGrpcServiceClient series,
    MediaGrpcService.MediaGrpcServiceClient media,
    StaffLookup staffLookup,
    SiteLookup lookup,
    ToolContext context)
{
    [McpServerTool(Name = "admin_posts", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("posts", 1)]
    [Description("Lists posts as staff see them, including drafts and archived posts, newest first. Use for \"which drafts are waiting\" " +
        "(\"bài nháp\", \"chưa đăng\", \"đã lưu trữ\") and to list posts by status, author, category or date. total is the number of matches. " +
        "The text of unpublished posts is not available.")]
    public async Task<ToolResult<StaffPost>> PostsAsync(
        [Description("any, draft, published or archived")]
        [AllowedValues("any", "draft", "published", "archived")]
        string status = "any",
        [Description("Keyword in the title. Leave out to list all.")] string? search = null,
        [Description("Author name")] string? author = null,
        [Description("Category name")] string? category = null,
        [Description("Created on or after this day, yyyy-MM-dd")] string? from = null,
        [Description("Created on or before this day, yyyy-MM-dd")] string? to = null,
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(status, "status", "any", "draft", "published", "archived");
        var request = new PostParams
        {
            Search = search?.Trim() ?? string.Empty,
            CreatedAtFrom = ToolInput.From(from),
            CreatedAtTo = ToolInput.To(to),
            Limit = ToolInput.Limit(limit)
        };
        if (status != "any") request.Statuses.Add(status);
        var by = string.IsNullOrWhiteSpace(author) ? null : await lookup.AuthorAsync(author, cancellationToken);
        var inCategory = string.IsNullOrWhiteSpace(category) ? null : await lookup.CategoryAsync(category, cancellationToken);
        if (by != null) request.AuthorIds.Add(by.Id);
        if (inCategory != null) request.CategoryIds.Add(inCategory.Id);

        var catalog = await ToolCall.RunAsync(posts.ListPostsAsync(request, cancellationToken: cancellationToken));
        var names = await lookup.NamesAsync(catalog.Posts.Select(post => post.AuthorId), cancellationToken);
        var items = catalog.Posts.Select(post => new StaffPost(
            post.Title, $"/admin/posts/{post.Id}", post.Status, names.GetValueOrDefault(post.AuthorId, string.Empty),
            post.Category?.Name ?? string.Empty, post.Tags.Select(tag => tag.Name).ToList(), PersonalData.Redact(post.Summary, 300),
            post.IsFeatured, VietnamTime.Text(post.CreatedAt), VietnamTime.Text(post.PublishedAt), VietnamTime.Text(post.UpdatedAt),
            post.ViewCount, post.SaveCount)).ToList();
        return new(items, items.Select(item => new ToolReference(item.Title, item.Url, StatusLabel(item.Status))).ToList())
        {
            Total = catalog.TotalCount,
            Note = ToolText.Filters(("author", by == null ? null : SiteLookup.NameOf(by)), ("category", inCategory?.Name))
        };
    }

    [McpServerTool(Name = "admin_comments", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("comments", 1)]
    [Description("Lists comments of every status, newest first. Use for moderation questions: what is waiting for approval (\"chờ duyệt\"), " +
        "spam, rejected, recent comments on the whole site, or comments containing a word. total is the number of matches.")]
    public async Task<ToolResult<StaffComment>> CommentsAsync(
        [Description("any, pending = waiting for approval, approved, spam or rejected")]
        [AllowedValues("any", "pending", "approved", "spam", "rejected")]
        string status = "any",
        [Description("Word in the comment, the writer's name or the post title")] string? search = null,
        [Description("Title, slug or link of one post")] string? post = null,
        [Description(ToolInput.FromDescription)] string? from = null,
        [Description(ToolInput.ToDescription)] string? to = null,
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(status, "status", "any", "pending", "approved", "spam", "rejected");
        var request = new AdminCommentParams
        {
            Status = status == "any" ? string.Empty : status,
            Search = search?.Trim() ?? string.Empty,
            CreatedAtFrom = ToolInput.From(from),
            CreatedAtTo = ToolInput.To(to),
            Limit = ToolInput.Limit(limit)
        };
        if (!string.IsNullOrWhiteSpace(post)) request.PostId = (await staffLookup.PostAsync(post, cancellationToken)).Id;
        var catalog = await ToolCall.RunAsync(posts.ListAdminCommentsAsync(request, cancellationToken: cancellationToken));
        var authorOf = await lookup.CommentAuthorsAsync(catalog.Comments, cancellationToken);
        return new(
            catalog.Comments.Select(comment => new StaffComment(
                authorOf(comment), PersonalData.Redact(comment.Content, 300), comment.Status, comment.PostTitle,
                SiteLookup.PostUrl(comment.PostSlug), PersonalData.Redact(comment.ParentContent, 120), VietnamTime.Text(comment.CreatedAt))).ToList(),
            [new ToolReference(ToolText.Pick("Quản lý bình luận", "Comments", context.Culture), "/admin/comments", ToolText.Count(
                catalog.TotalCount, "bình luận", catalog.TotalCount == 1 ? "comment" : "comments", context.Culture))])
        {
            Total = catalog.TotalCount
        };
    }

    [McpServerTool(Name = "admin_taxonomy", ReadOnly = true, UseStructuredContent = true)]
    [RequireStaff]
    [Description("Lists categories, tags or series as staff see them, including the switched-off ones, newest first. Use for \"which " +
        "categories are hidden\" (\"chuyên mục đang tắt\") or details of one. For the number of posts in each use topics_list.")]
    public async Task<ToolResult<TaxonomyItem>> TaxonomyAsync(
        [Description("categories, tags or series")]
        [AllowedValues("categories", "tags", "series")]
        string kind = "categories",
        [Description("any, active or inactive = switched off, hidden")]
        [AllowedValues("any", "active", "inactive")]
        string state = "any",
        [Description("Keyword in the name. Leave out to list all.")] string? search = null,
        [Description(ToolInput.LimitDescription)] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(kind, "kind", "categories", "tags", "series");
        ToolInput.OneOf(state, "state", "any", "active", "inactive");
        context.RequireRead(kind);
        var text = search?.Trim() ?? string.Empty;
        var size = ToolInput.Limit(limit);
        List<TaxonomyItem> items;
        bool hasMore;
        if (kind == "categories")
        {
            var request = new CategoryParams { Search = text, Limit = size };
            if (state != "any") request.IsActive = state == "active";
            var catalog = await ToolCall.RunAsync(categories.GetCategoriesCatalogAsync(request, cancellationToken: cancellationToken));
            hasMore = catalog.After.Length > 0;
            items = catalog.Categories.Select(item => new TaxonomyItem(
                item.Name, item.Slug, item.ParentName, item.IsActive, item.Description, VietnamTime.Text(item.CreatedAt))).ToList();
        }
        else if (kind == "tags")
        {
            var request = new TagParams { Search = text, Limit = size };
            if (state != "any") request.IsActive = state == "active";
            var catalog = await ToolCall.RunAsync(tags.GetTagsCatalogAsync(request, cancellationToken: cancellationToken));
            hasMore = catalog.After.Length > 0;
            items = catalog.Tags.Select(item => new TaxonomyItem(
                item.Name, item.Slug, string.Empty, item.IsActive, item.Description, VietnamTime.Text(item.CreatedAt))).ToList();
        }
        else
        {
            var request = new SeriesParams { Search = text, Limit = size };
            if (state != "any") request.IsActive = state == "active";
            var catalog = await ToolCall.RunAsync(series.GetSeriesCatalogAsync(request, cancellationToken: cancellationToken));
            hasMore = catalog.After.Length > 0;
            items = catalog.Series.Select(item => new TaxonomyItem(
                item.Title, item.Slug, string.Empty, item.IsActive, item.Description, VietnamTime.Text(item.CreatedAt))).ToList();
        }
        var title = kind switch
        {
            "categories" => ToolText.Pick("Chuyên mục", "Categories", context.Culture),
            "tags" => ToolText.Pick("Thẻ", "Tags", context.Culture),
            _ => "Series"
        };
        return new(items, [new ToolReference(title, $"/admin/{kind}", string.Empty)]) { Note = More(hasMore) };
    }

    [McpServerTool(Name = "admin_media", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("media", 1)]
    [Description("Lists uploaded files with type, size, uploader and date. Use for \"latest uploads\" (\"ảnh mới tải lên\"), \"largest files\" " +
        "(\"file nặng nhất\") or to find a file. total is the number of matches. For total storage use admin_dashboard with area media.")]
    public async Task<ToolResult<MediaItem>> MediaAsync(
        [Description("newest or largest")]
        [AllowedValues("newest", "largest")]
        string sort = "newest",
        [Description("Keyword in the file name, alternative text or caption")] string? search = null,
        [Description("Exact file type such as image/png or application/pdf")] string? mimeType = null,
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(sort, "sort", "newest", "largest");
        var catalog = await ToolCall.RunAsync(media.GetFilesCatalogAsync(new FileParams
        {
            Search = search?.Trim() ?? string.Empty,
            MimeType = mimeType?.Trim() ?? string.Empty,
            SortBy = sort == "largest" ? "size" : string.Empty,
            Limit = ToolInput.Limit(limit)
        }, cancellationToken: cancellationToken));
        var names = await lookup.NamesAsync(catalog.Files.Select(file => file.UploaderId), cancellationToken);
        return new(
            catalog.Files.Select(file => new MediaItem(
                PersonalData.Redact(file.OriginalFileName.Length > 0 ? file.OriginalFileName : file.FileName), file.MimeType, file.FileSize,
                SizeOf(file.FileSize), file.Width > 0 ? $"{file.Width}x{file.Height}" : string.Empty, file.AltText.Length > 0,
                names.GetValueOrDefault(file.UploaderId, string.Empty), VietnamTime.Text(file.CreatedAt))).ToList(),
            [new ToolReference(ToolText.Pick("Thư viện media", "Media library", context.Culture), "/admin/media", string.Empty)])
        {
            Total = catalog.TotalCount
        };
    }

    internal static string? More(bool hasMore) => hasMore ? "There are more than the ones listed. Use admin_report or a filter for exact numbers." : null;

    private string StatusLabel(string status) => status switch
    {
        "draft" => ToolText.Pick("Bản nháp", "Draft", context.Culture),
        "published" => ToolText.Pick("Đã xuất bản", "Published", context.Culture),
        "archived" => ToolText.Pick("Đã lưu trữ", "Archived", context.Culture),
        _ => status
    };

    private static string SizeOf(long bytes) => bytes switch
    {
        >= 1024 * 1024 => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{bytes / 1024d / 1024d:0.#} MB"),
        >= 1024 => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{bytes / 1024d:0.#} KB"),
        _ => $"{bytes} B"
    };
}
