using System.Text.RegularExpressions;
using Contracts.Protos.Auth;
using Contracts.Protos.Post;
using ModelContextProtocol;

namespace Assistant.Application.Tools;

/// <summary>Turns the names people type into the post, author or topic they mean.</summary>
public sealed partial class SiteLookup(
    PostGrpcService.PostGrpcServiceClient posts,
    SeriesGrpcService.SeriesGrpcServiceClient series,
    UserGrpcService.UserGrpcServiceClient users)
{
    private const int MaxAuthors = 100;

    public Task<ContentOverviewSummary> OverviewAsync(ContentOverviewQuery query, CancellationToken cancellationToken) =>
        ToolCall.RunAsync(posts.GetContentOverviewAsync(query, cancellationToken: cancellationToken));

    public async Task<PublicCategoryStatistic> CategoryAsync(string name, CancellationToken cancellationToken) =>
        NameMatch.Require((await OverviewAsync(new(), cancellationToken)).Categories, name, "category",
            item => item.Name, item => item.Slug);

    public async Task<PublicTagStatistic> TagAsync(string name, CancellationToken cancellationToken) =>
        NameMatch.Require((await OverviewAsync(new(), cancellationToken)).Tags, name.TrimStart('#'), "tag",
            item => item.Name, item => item.Slug);

    public async Task<SeriesProfileMessage> SeriesAsync(string name, CancellationToken cancellationToken) =>
        NameMatch.Require((await ListSeriesAsync(cancellationToken)).Series, name, "series", item => item.Title, item => item.Slug);

    public Task<SeriesCatalog> ListSeriesAsync(CancellationToken cancellationToken) => ToolCall.RunAsync(
        series.GetSeriesCatalogAsync(new SeriesParams { IsActive = true, Limit = 100 }, cancellationToken: cancellationToken));

    public async Task<PublicUserProfileMessage> AuthorAsync(string name, CancellationToken cancellationToken)
    {
        var overview = await OverviewAsync(new(), cancellationToken);
        var authors = await ProfilesAsync(overview.Authors.Select(author => author.AuthorId), cancellationToken);
        Func<PublicUserProfileMessage, string>[] names = [item => item.DisplayName, item => item.Username];
        if (NameMatch.Person(authors, name, "author", names) is { } author) return author;

        // Somebody without a published post, or outside the most active authors.
        var found = await ToolCall.RunAsync(users.ListPublicUsersAsync(
            new PublicUserQuery { Search = name.Trim(), Limit = 20 }, cancellationToken: cancellationToken));
        return NameMatch.Person(found.Users, name, "author", names) ??
            throw NameMatch.NotFound("author", name, authors.Select(item => item.DisplayName));
    }

    /// <summary>Public profiles of up to 100 people.</summary>
    public async Task<IReadOnlyList<PublicUserProfileMessage>> ProfilesAsync(
        IEnumerable<long> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.Where(id => id > 0).Distinct().Take(MaxAuthors).ToArray();
        if (wanted.Length == 0) return [];
        var catalog = await ToolCall.RunAsync(users.ListPublicUsersAsync(
            new PublicUserQuery { Ids = { wanted }, Limit = MaxAuthors }, cancellationToken: cancellationToken));
        return catalog.Users;
    }

    public async Task<Dictionary<long, string>> NamesAsync(IEnumerable<long> ids, CancellationToken cancellationToken) =>
        (await ProfilesAsync(ids, cancellationToken)).ToDictionary(user => user.Id, NameOf);

    /// <summary>Names of the people who wrote the comments. Older comments do not carry a name of their own.</summary>
    public async Task<Func<CommentDto, string>> CommentAuthorsAsync(
        IEnumerable<CommentDto> comments, CancellationToken cancellationToken)
    {
        var names = await NamesAsync(comments.Where(comment => comment.AuthorName.Length == 0)
            .Select(comment => comment.UserId), cancellationToken);
        return comment => comment.AuthorName.Length > 0
            ? PersonalData.Redact(comment.AuthorName)
            : names.GetValueOrDefault(comment.UserId, string.Empty);
    }

    /// <summary>A published post by title, slug or link.</summary>
    public async Task<PostDto> PostAsync(string text, CancellationToken cancellationToken, bool certain = false)
    {
        var slug = SlugOf(text);
        if (slug.Length == 0) throw new McpException("post must be the title, slug or link of a post.");
        if (!slug.Contains(' '))
        {
            var direct = await ToolCall.FindAsync(posts.GetPublicPostAsync(
                AdminPostId(text) is { } id ? new PostLookup { Id = id } : new PostLookup { Slug = slug }, cancellationToken: cancellationToken));
            if (direct != null) return direct.Post;
        }

        var match = await PostByTitleAsync(slug, async allWords => (await ToolCall.RunAsync(posts.ListPublicPostsAsync(
            new PublicPostParams { Search = slug.Replace('-', ' '), MatchAllWords = allWords, SortBy = "popular", Limit = 50 },
            cancellationToken: cancellationToken))).Posts, certain);
        // The list leaves out some figures that only the single post has.
        return (await ToolCall.FindAsync(posts.GetPublicPostAsync(
            new PostLookup { Id = match.Id }, cancellationToken: cancellationToken)))?.Post ?? match;
    }

    /// <summary>
    /// Posts holding every word come first. The looser search finds any of the words, so on a large site the wanted post may not be
    /// among its first results; it only helps when the person got a word wrong.
    /// </summary>
    public static async Task<PostDto> PostByTitleAsync(
        string title, Func<bool, Task<IReadOnlyCollection<PostDto>>> searchAsync, bool certain = false)
    {
        var found = await searchAsync(true);
        if (found.Count == 0) found = await searchAsync(false);
        if (!certain) return NameMatch.Require(found, title, "post", item => item.Title, item => item.Slug);
        return NameMatch.Certain(found, title, "post", item => item.Title, item => item.Slug)
            ?? throw NameMatch.NotFound("post", title, found.Select(item => item.Title), certain: true);
    }

    /// <summary>"/admin/posts/12" -> 12.</summary>
    public static long? AdminPostId(string text) =>
        AdminPostLink().Match(text) is { Success: true } match && long.TryParse(match.Groups[1].Value, out var id) ? id : null;

    [GeneratedRegex(@"/admin/posts/(\d+)")]
    private static partial Regex AdminPostLink();

    /// <summary>"https://site/posts/abc?x=1" -> "abc". Anything that is not a post link stays as typed.</summary>
    public static string SlugOf(string text)
    {
        const string marker = "/posts/";
        var start = text.IndexOf(marker, StringComparison.Ordinal);
        return start < 0 ? text.Trim() : Uri.UnescapeDataString(text[(start + marker.Length)..].Split('?', '#', '/')[0]).Trim();
    }

    public static string NameOf(PublicUserProfileMessage user) =>
        PersonalData.Redact(user.DisplayName.Length > 0 ? user.DisplayName : user.Username);

    public static string UrlOf(PublicUserProfileMessage user) =>
        // Some people use their e-mail address or phone number as username; the page also opens by id.
        $"/authors/{(user.Username.Length == 0 || PersonalData.Redact(user.Username) != user.Username ? user.Id.ToString() : Uri.EscapeDataString(user.Username))}";

    public static string PostUrl(string slug) => $"/posts/{Uri.EscapeDataString(slug)}";
}
