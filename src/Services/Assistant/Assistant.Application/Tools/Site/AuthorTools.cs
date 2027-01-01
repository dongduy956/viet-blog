using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Assistant.Application.Tools.Posts;
using Contracts.Protos.Auth;
using Contracts.Protos.Post;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Site;

public sealed record AuthorItem(string Name, string Url, long Posts, long Views, long Followers);

public sealed record AuthorDetail(
    string Name, string Username, string Url, string Bio, string JoinedAt, long Posts, long Views, long Followers, long Following,
    IReadOnlyList<string> Categories, IReadOnlyList<PostItem> MostViewedPosts, IReadOnlyList<PostItem> LatestPosts);

[McpServerToolType]
public sealed class AuthorTools(PostGrpcService.PostGrpcServiceClient posts, SiteLookup lookup, ToolContext context)
{
    private const int ShownPosts = 3;

    [McpServerTool(Name = "authors_list", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("Ranks the authors of the site by published posts, views or followers. Use for \"who writes the most\" " +
        "(\"tác giả nào viết nhiều nhất\", \"tác giả nổi bật\", \"ai được theo dõi nhiều\") and to list the authors, also within one category.")]
    public async Task<ToolResult<AuthorItem>> ListAsync(
        [Description("posts = most posts, views = most viewed, followers = most followed")]
        [AllowedValues("posts", "views", "followers")]
        string sort = "posts",
        [Description("Only authors writing in this category. Leave out for the whole site.")] string? category = null,
        [Description(ToolInput.LimitDescription)] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(sort, "sort", "posts", "views", "followers");
        var query = new ContentOverviewQuery();
        if (!string.IsNullOrWhiteSpace(category)) query.CategorySlug = (await lookup.CategoryAsync(category, cancellationToken)).Slug;
        var overview = await lookup.OverviewAsync(query, cancellationToken);
        var figures = overview.Authors.ToDictionary(author => author.AuthorId);
        var ranked = (sort == "views" ? overview.Authors.OrderByDescending(author => author.ViewCount) : overview.Authors.AsEnumerable())
            .Select(author => author.AuthorId).ToList();
        var items = (await lookup.ProfilesAsync(ranked, cancellationToken))
            .Select(user => ToItem(user, figures[user.Id].PostCount, figures[user.Id].ViewCount));
        var culture = context.Culture;
        var shown = (sort switch
        {
            "views" => items.OrderByDescending(item => item.Views),
            "followers" => items.OrderByDescending(item => item.Followers),
            _ => items.OrderByDescending(item => item.Posts)
        }).ThenBy(item => item.Name, StringComparer.Ordinal).Take(ToolInput.Limit(limit)).ToList();
        return new(shown, shown.Select(item => new ToolReference(item.Name, item.Url, sort switch
        {
            "views" => ToolText.Views(item.Views, "all", culture),
            "followers" => Followers(item.Followers),
            _ => ToolText.Count(item.Posts, "bài viết", item.Posts == 1 ? "post" : "posts", culture)
        })).ToList())
        {
            Total = overview.TotalAuthors
        };
    }

    [McpServerTool(Name = "authors_detail", ReadOnly = true, UseStructuredContent = true)]
    [AllowAnonymous]
    [Description("The public profile of one author: bio, join date, number of posts, views, followers, the categories they write in, and " +
        "their most viewed and latest posts. Use for \"who is ...\" (\"... là ai\") and figures about one author.")]
    public async Task<ToolResult<AuthorDetail>> DetailAsync(
        [Description("Display name or username. Part of the name is enough.")] string author,
        CancellationToken cancellationToken = default)
    {
        var user = await lookup.AuthorAsync(author, cancellationToken);
        var overviewCall = lookup.OverviewAsync(new ContentOverviewQuery { AuthorId = user.Id }, cancellationToken);
        var popularCall = PostsAsync(user.Id, "popular", cancellationToken);
        var latest = await PostsAsync(user.Id, string.Empty, cancellationToken);
        var overview = await overviewCall;
        var item = new AuthorDetail(
            SiteLookup.NameOf(user), PersonalData.Redact(user.Username), SiteLookup.UrlOf(user), PersonalData.Redact(user.Bio, 1000),
            VietnamTime.Text(user.CreatedAt), overview.TotalPosts, overview.TotalViews, user.FollowerCount, user.FollowingCount,
            overview.Categories.Where(category => category.PostCount > 0).Select(category => category.Name).ToList(),
            await popularCall, latest);
        return new([item], [new ToolReference(item.Name, item.Url, Followers(item.Followers))]);
    }

    internal static AuthorItem ToItem(PublicUserProfileMessage user, long postCount, long viewCount) =>
        new(SiteLookup.NameOf(user), SiteLookup.UrlOf(user), postCount, viewCount, user.FollowerCount);

    private async Task<IReadOnlyList<PostItem>> PostsAsync(long authorId, string sort, CancellationToken cancellationToken) =>
        (await ToolCall.RunAsync(posts.ListPublicPostsAsync(
            new PublicPostParams { AuthorId = authorId, SortBy = sort, Limit = ShownPosts }, cancellationToken: cancellationToken)))
        .Posts.Select(PostTools.ToItem).ToList();

    private string Followers(long count) =>
        ToolText.Count(count, "người theo dõi", count == 1 ? "follower" : "followers", context.Culture);
}
