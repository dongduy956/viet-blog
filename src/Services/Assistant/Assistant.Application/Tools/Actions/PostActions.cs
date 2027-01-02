using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Assistant.Application.Tools.Admin;
using Contracts.Protos.Post;
using Google.Protobuf.WellKnownTypes;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

public sealed record CreatePost(
    string Title, string Slug, string Summary, string Content, string Status, bool Featured, long CategoryId, long[] TagIds, long[] SeriesIds);

/// <summary>Null keeps what the post has at the moment of confirming.</summary>
/// <param name="Find">Words in the text that <paramref name="Replacement"/> takes the place of.</param>
/// <param name="Append">Goes below the text.</param>
/// <param name="Content">Replaces the whole text.</param>
public sealed record UpdatePosts(
    long[] Ids, string? Title, string? Slug, string? Summary, string? Find, string? Replacement, string? Append, string? Content,
    string? Status, bool? Featured, long? CategoryId, long[] AddTagIds, long[] RemoveTagIds, long[] AddSeriesIds, long[] RemoveSeriesIds);

public sealed record DeletePosts(long[] Ids);

[McpServerToolType]
public sealed partial class PostActions(
    PostGrpcService.PostGrpcServiceClient posts,
    StaffLookup staffLookup,
    TaxonomyLookup taxonomy,
    TimeProvider time,
    ToolContext context) : IActionHandler<CreatePost>, IActionHandler<UpdatePosts>, IActionHandler<DeletePosts>
{
    private const int MaxPosts = 20;
    private const string PostsDescription = "Titles, slugs or the url values from admin_posts, 1 to 20";

    [McpServerTool(Name = "admin_posts_create", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("posts", 2)]
    [Description("Creates a post for the person asking. Use when staff ask to write, draft or post an article: \"viết bài nháp về ...\", \"tạo bài " +
        "viết\", \"đăng bài\". Write the whole article yourself when they only give a topic. Saved as a draft unless they ask to publish.")]
    public async Task<ToolResult<string>> CreateAsync(
        [Description("Title")] string title,
        [Description("The complete article in Markdown, without the title")] string content,
        [Description("One or two sentences for lists")] string? summary = null,
        [Description("Name of an existing category")] string? category = null,
        [Description("Names of existing tags")] string[]? tags = null,
        [Description("Names of existing series")] string[]? series = null,
        [Description("draft, or published to put it online at once")]
        [AllowedValues("draft", "published")]
        string status = "draft",
        [Description("true to feature it on the home page")] bool featured = false,
        CancellationToken cancellationToken = default)
    {
        if (ToolInput.OneOf(status, "status", "draft", "published") == "published") context.Require("posts", 16);
        var name = ToolInput.Required(title, "title", 255);
        var text = ToolInput.Required(content, "content", 100_000);
        var slug = Slug.From(name);
        if (slug.Length == 0) throw new McpException("title must contain letters or digits.");
        var inCategory = string.IsNullOrWhiteSpace(category) ? null : await taxonomy.FindAsync("categories", category, cancellationToken);
        var withTags = await taxonomy.FindAllAsync("tags", tags, cancellationToken);
        var inSeries = await taxonomy.FindAllAsync("series", series, cancellationToken);
        return Proposal.Of(
            status == "published"
                ? context.Pick($"Đăng bài mới: {name}", $"Publish a new post: {name}")
                : context.Pick($"Tạo bài nháp: {name}", $"Create a draft: {name}"),
            [
                Proposal.Line(context.Pick("Tóm tắt", "Summary"), summary?.Trim()),
                Proposal.Line(context.Pick("Chuyên mục", "Category"), inCategory?.Name),
                Proposal.Line(context.Pick("Thẻ", "Tags"), Names(withTags)),
                Proposal.Line("Series", Names(inSeries)),
                featured ? context.Pick("Bài nổi bật", "Featured") : null,
                Proposal.Line(context.Pick("Nội dung", "Content"), Proposal.Cut(text, 1500))
            ],
            new CreatePost(name, slug, summary?.Trim() ?? string.Empty, text, status, featured, inCategory?.Id ?? 0,
                withTags.Select(tag => tag.Id).ToArray(), inSeries.Select(item => item.Id).ToArray()));
    }

    [McpServerTool(Name = "admin_posts_update", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("posts", 4)]
    [Description("Changes posts: publish a draft (\"xuất bản\", \"đăng bài nháp\"), unpublish (\"gỡ bài\", \"chuyển về nháp\"), archive (\"lưu " +
        "trữ\"), feature (\"ghim\", \"nổi bật\"), or edit title, summary, text, category, tags and series. Several posts can get the same change. " +
        "Anything left out stays as it is.")]
    public async Task<ToolResult<string>> UpdateAsync(
        [Description(PostsDescription)] string[] posts,
        [Description("published, draft, archived, or keep = do not change")]
        [AllowedValues("keep", "published", "draft", "archived")]
        string status = "keep",
        [Description("true to feature, false to stop featuring")] bool? featured = null,
        [Description("New title, for one post only")] string? title = null,
        [Description("New slug, for one post only. Old links lead to the new address.")] string? slug = null,
        [Description("New summary, for one post only")] string? summary = null,
        [Description("To correct the text of one post: the exact words that are in it now, as short as possible")] string? findText = null,
        [Description("What to write instead of findText. Empty to only remove it.")] string? replaceWith = null,
        [Description("Markdown to add below the text of one post")] string? appendText = null,
        [Description("Only when the person asks to rewrite the whole post or gives the complete new text: the new text in Markdown. All of the " +
            "old text, images and links are replaced. Use findText or appendText for everything smaller.")] string? content = null,
        [Description("Name of the new category")] string? category = null,
        [Description("Names of tags to add")] string[]? addTags = null,
        [Description("Names of tags to take off")] string[]? removeTags = null,
        [Description("Names of series to add the posts to")] string[]? addSeries = null,
        [Description("Names of series to take the posts out of")] string[]? removeSeries = null,
        CancellationToken cancellationToken = default)
    {
        var newStatus = ToolInput.OneOf(status, "status", "keep", "published", "draft", "archived") == "keep" ? null : status;
        var found = await FindAsync(posts, cancellationToken);
        if (newStatus != null && found.Any(post => PostState.Of(post, time) != newStatus)) context.Require("posts", 16);
        var single = new[] { title, slug, summary, findText, appendText, content }.Any(value => !string.IsNullOrWhiteSpace(value));
        if (single && found.Count > 1) throw new McpException("title, slug, summary and text can only be changed for one post at a time.");
        var newTitle = ToolInput.Optional(title, "title", 255);
        var newSlug = string.IsNullOrWhiteSpace(slug) ? null : Slug.From(slug);
        var newText = ToolInput.Optional(content, "content", 100_000);
        var find = ToolInput.Optional(findText, "findText", 2000);
        var replacement = find == null ? null : ToolInput.Optional(replaceWith, "replaceWith", 20_000) ?? string.Empty;
        var addition = ToolInput.Optional(appendText, "appendText", 20_000);
        if (newText != null && (find != null || addition != null))
            throw new McpException("content replaces the whole text, so it cannot be combined with findText or appendText.");
        if (new[] { newText, replacement, addition }.Any(text => text?.Contains(PersonalData.Hidden) == true))
            throw new McpException($"The new text contains {PersonalData.Hidden}, which stands for contact details you cannot see. Leave that part as it is.");
        var textChanges = find == null && addition == null && newText == null
            ? [] : await DescribeTextAsync(found[0].Id, find, replacement, addition, newText, cancellationToken);
        var newSummary = ToolInput.Optional(summary, "summary", 1000);
        var inCategory = string.IsNullOrWhiteSpace(category) ? null : await taxonomy.FindAsync("categories", category, cancellationToken);
        var tagsOn = await taxonomy.FindAllAsync("tags", addTags, cancellationToken);
        var tagsOff = await taxonomy.FindAllAsync("tags", removeTags, cancellationToken);
        var seriesOn = await taxonomy.FindAllAsync("series", addSeries, cancellationToken);
        var seriesOff = await taxonomy.FindAllAsync("series", removeSeries, cancellationToken);
        var first = found[0];
        var one = found.Count == 1 ? first : null;
        List<string?> changes =
        [
            newStatus == null ? null : Proposal.Change(
                context.Pick("Trạng thái", "Status"), one == null ? null : StatusName(PostState.Of(one, time)), StatusName(newStatus)),
            featured switch
            {
                true => context.Pick("Đặt làm bài nổi bật", "Feature"),
                false => context.Pick("Bỏ nổi bật", "Stop featuring"),
                _ => null
            },
            Proposal.Change(context.Pick("Tiêu đề", "Title"), first.Title, newTitle),
            Proposal.Change(context.Pick("Đường dẫn", "Slug"), first.Slug, newSlug),
            Proposal.Line(context.Pick("Tóm tắt mới", "New summary"), newSummary),
            Proposal.Change(context.Pick("Chuyên mục", "Category"), one?.Category?.Name, inCategory?.Name),
            Proposal.Line(context.Pick("Thêm thẻ", "Add tags"), Names(tagsOn)),
            Proposal.Line(context.Pick("Bỏ thẻ", "Remove tags"), Names(tagsOff)),
            Proposal.Line(context.Pick("Thêm vào series", "Add to series"), Names(seriesOn)),
            Proposal.Line(context.Pick("Bỏ khỏi series", "Remove from series"), Names(seriesOff)),
            .. textChanges
        ];
        if (changes.All(change => change == null)) throw new McpException("Say what to change, for example status or title.");
        return Proposal.Of(
            one != null ? context.Pick($"Sửa bài: {one.Title}", $"Update post: {one.Title}")
                : context.Pick($"Sửa {Count(found.Count)}", $"Update {Count(found.Count)}"),
            one != null ? changes : changes.Concat(found.Select(post => post.Title)),
            new UpdatePosts(
                found.Select(post => post.Id).ToArray(), newTitle, newSlug, newSummary, find, replacement, addition, newText, newStatus, featured, inCategory?.Id,
                Ids(tagsOn), Ids(tagsOff), Ids(seriesOn), Ids(seriesOff)),
            dangerous: newText != null);
    }

    [McpServerTool(Name = "admin_posts_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("posts", 8)]
    [Description("Deletes one or more posts. Use when staff ask for it: \"xóa bài ...\", \"bỏ bài viết ...\", \"xóa hai bài ...\". Pass the titles as they " +
        "wrote them: this tool finds the posts itself. Only for posts without a title (\"bài mới nhất\", \"hết bài nháp\") get the url values " +
        "from admin_posts first. To only hide a post use admin_posts_update.")]
    public async Task<ToolResult<string>> DeleteAsync(
        [Description(PostsDescription)] string[] posts,
        CancellationToken cancellationToken = default)
    {
        var found = await FindAsync(posts, cancellationToken);
        return Proposal.Of(
            found.Count == 1 ? context.Pick($"Xóa bài: {found[0].Title}", $"Delete post: {found[0].Title}")
                : context.Pick($"Xóa {Count(found.Count)}", $"Delete {Count(found.Count)}"),
            [
                .. found.Select(post => $"{post.Title} ({StatusName(PostState.Of(post, time))})"),
                context.Pick("Bài được chuyển vào Thùng rác và khôi phục được từ đó.", "Deleted posts go to the trash and can be restored from there.")
            ],
            new DeletePosts(found.Select(post => post.Id).ToArray()), dangerous: true);
    }

    public async Task<ActionOutcome> RunAsync(CreatePost command, CancellationToken cancellationToken)
    {
        var request = new PostCreation
        {
            AuthorId = context.User.UserId,
            CategoryId = command.CategoryId,
            Title = command.Title,
            Slug = command.Slug,
            Summary = command.Summary,
            Content = command.Content,
            ContentType = "markdown",
            TagIds = { command.TagIds },
            SeriesIds = { command.SeriesIds },
            IsFeatured = command.Featured,
            Status = command.Status
        };
        PostDetail created;
        try
        {
            created = await ToolCall.RunAsync(posts.CreatePostAsync(request, cancellationToken: cancellationToken));
        }
        // The slug comes from the title, and another post, also a deleted one, may have had the same title.
        catch (ServiceFailureException failure) when (failure.StatusCode == 409)
        {
            request.Slug = $"{command.Slug}-{VietnamTime.From(time.GetUtcNow()):yyyyMMddHHmmss}";
            created = await ToolCall.RunAsync(posts.CreatePostAsync(request, cancellationToken: cancellationToken));
        }
        return new(
            command.Status == "published"
                ? context.Pick($"Đã đăng bài {command.Title}.", $"Published {command.Title}.")
                : context.Pick($"Đã tạo bài nháp {command.Title}.", $"Created the draft {command.Title}."),
            Link(created.Post));
    }

    public async Task<ActionOutcome> RunAsync(UpdatePosts command, CancellationToken cancellationToken)
    {
        PostDto? last = null;
        var (done, problem) = await ActionRunner.EachAsync(command.Ids, context.Culture,
            async id => last = await UpdateAsync(id, command, cancellationToken));
        if (problem != null)
            return new(context.Pick(
                $"Mới sửa được {done}/{command.Ids.Length} bài, tính từ bài đầu tiên trên thẻ. Bài tiếp theo bị lỗi: {problem}",
                $"Updated only the first {done} of {command.Ids.Length} posts on the card. The next one failed: {problem}"), Page(), Partial: true);
        return command.Ids.Length == 1 && last != null
            ? new(context.Pick($"Đã sửa bài {last.Title}.", $"Updated {last.Title}."), Link(last))
            : new(context.Pick($"Đã sửa {Count(command.Ids.Length)}.", $"Updated {Count(command.Ids.Length)}."), Page());
    }

    public async Task<ActionOutcome> RunAsync(DeletePosts command, CancellationToken cancellationToken)
    {
        var result = await ToolCall.RunAsync(posts.DeletePostsAsync(
            new BatchDeletion { Ids = { command.Ids } }, cancellationToken: cancellationToken));
        return new(context.Pick($"Đã xóa {Count(result.DeletedCount)}.", $"Deleted {Count(result.DeletedCount)}."), Page());
    }

    // The service replaces category, tags, series and the featured mark, so they are sent back as they are now.
    private async Task<PostDto> UpdateAsync(long id, UpdatePosts command, CancellationToken cancellationToken)
    {
        var current = (await ToolCall.RunAsync(posts.GetPostAsync(new PostLookup { Id = id }, cancellationToken: cancellationToken))).Post;
        var request = new PostUpdate
        {
            Id = id,
            Title = command.Title ?? string.Empty,
            Slug = command.Slug ?? string.Empty,
            Content = NewText(current.Content, command) ?? string.Empty,
            Status = command.Status ?? string.Empty,
            CategoryId = command.CategoryId ?? current.Category?.Id ?? 0,
            IsFeatured = command.Featured ?? current.IsFeatured,
            TagIds = { current.Tags.Select(tag => tag.Id).Except(command.RemoveTagIds).Union(command.AddTagIds) },
            SeriesIds = { current.Series.Select(item => item.Id).Except(command.RemoveSeriesIds).Union(command.AddSeriesIds) }
        };
        if (command.Summary != null) request.Summary = command.Summary;
        // Without a time a scheduled post would keep waiting.
        if (command.Status == "published" && PostState.Of(current, time) == PostState.Scheduled) request.PublishAt = time.GetUtcNow().ToTimestamp();
        return (await ToolCall.RunAsync(posts.UpdatePostAsync(request, cancellationToken: cancellationToken))).Post;
    }

    private string? NewText(string current, UpdatePosts command)
    {
        if (command.Content != null) return command.Content;
        if (command.Find == null && command.Append == null) return null;
        var text = current;
        if (command.Find != null)
        {
            if (!Words(command.Find).IsMatch(text))
                throw new McpException(context.Pick("Bài viết vừa được sửa nên không còn đoạn cần thay. Bạn nhờ mình chuẩn bị lại nhé.",
                    "The post was changed in the meantime and no longer has those words. Please ask me to prepare this again."));
            text = Words(command.Find).Replace(text, _ => command.Replacement ?? string.Empty);
        }
        if (command.Append != null) text = $"{text.TrimEnd()}\n\n{command.Append}";
        return text.Trim().Length > 0 ? text : throw new McpException(
            context.Pick("Bài viết sẽ không còn nội dung nào.", "The post would have no text left."));
    }

    // The model reads the text without line breaks.
    private static Regex Words(string text) => new(string.Join(@"\s+", Spaces().Split(text.Trim()).Select(Regex.Escape)));

    private async Task<List<string?>> DescribeTextAsync(
        long id, string? find, string? replacement, string? addition, string? newText, CancellationToken cancellationToken)
    {
        // Lists leave the text out.
        var current = (await ToolCall.RunAsync(posts.GetPostAsync(new PostLookup { Id = id }, cancellationToken: cancellationToken))).Post.Content;
        if (newText != null && RepeatsOldText(current, newText))
            throw new McpException("This is mostly the old text again, and copying it would lose its images, links or end. Use findText and " +
                "replaceWith for the words that change, or appendText to add something.");
        if (newText != null)
            return
            [
                context.Pick(
                    $"Toàn bộ nội dung cũ được thay. Bản cũ còn trong Lịch sử phiên bản: {current.Length} ký tự, {Images().Count(current)} ảnh, {Links().Count(current)} liên kết.",
                    $"All of the old text is replaced. It stays in the version history: {current.Length} characters, {Images().Count(current)} images, {Links().Count(current)} links."),
                Proposal.Line(context.Pick($"Nội dung mới ({newText.Length} ký tự)", $"New text ({newText.Length} characters)"), Proposal.Cut(newText, 1500))
            ];
        var places = find == null ? 0 : Words(find).Count(current);
        if (find != null && places == 0)
            throw new McpException("findText is not in the post like that. It may have formatting or a link in the middle. Try fewer words that stand " +
                "next to each other, or ask the person for the exact words.");
        return
        [
            find == null ? null : Proposal.Line(
                context.Pick($"Trong nội dung, {places} chỗ", $"In the text, {places} {(places == 1 ? "place" : "places")}"),
                $"“{find}” → “{replacement}”"),
            Proposal.Line(context.Pick("Thêm vào cuối bài", "Add at the end"), addition)
        ];
    }

    // The model only sees a shortened copy of a post without images and links.
    private static bool RepeatsOldText(string current, string newText)
    {
        var (before, after) = (Phrases(current), Phrases(newText));
        if (after.Count == 0 || after.Count(before.Contains) < after.Count / 2.0) return false;
        return before.SetEquals(after) || after.Count < before.Count * 0.9 || Images().Count(newText) < Images().Count(current) ||
            Links().Count(newText) < Links().Count(current);
    }

    private static HashSet<string> Phrases(string content)
    {
        var words = NameMatch.Normalize(PostText.Plain(content)).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return Enumerable.Range(0, Math.Max(0, words.Length - 2)).Select(index => string.Join(' ', words, index, 3)).ToHashSet();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"!\[[^\]]*\]\(|<img\b", RegexOptions.IgnoreCase)]
    private static partial Regex Images();

    [GeneratedRegex(@"(?<!!)\[[^\]]*\]\(|<a\s", RegexOptions.IgnoreCase)]
    private static partial Regex Links();

    private async Task<List<PostDto>> FindAsync(string[] names, CancellationToken cancellationToken)
    {
        if (names.Length is 0 or > MaxPosts) throw new McpException($"posts must hold 1 to {MaxPosts} posts.");
        var found = new List<PostDto>();
        foreach (var name in names) found.Add(await staffLookup.PostAsync(name, cancellationToken, certain: true));
        return found.DistinctBy(post => post.Id).ToList();
    }

    private static long[] Ids(IEnumerable<TaxonomyEntry> items) => items.Select(item => item.Id).ToArray();

    private static string Names(IEnumerable<TaxonomyEntry> items) => string.Join(", ", items.Select(item => item.Name));

    private string Count(long count) => ToolText.Count(count, "bài viết", count == 1 ? "post" : "posts", context.Culture);

    private string StatusName(string status) => PostState.Name(status, context.Culture);

    private static ToolReference Link(PostDto post) => new(post.Title, $"/admin/posts/{post.Id}", string.Empty);

    private ToolReference Page() => new(context.Pick("Quản lý bài viết", "Posts"), "/admin/posts", string.Empty);
}
