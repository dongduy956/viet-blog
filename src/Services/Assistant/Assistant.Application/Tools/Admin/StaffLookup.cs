using Contracts.Protos.Auth;
using Contracts.Protos.Post;
using ModelContextProtocol;

namespace Assistant.Application.Tools.Admin;

/// <summary>Finds what staff mean: posts with drafts included, accounts and roles.</summary>
public sealed class StaffLookup(
    PostGrpcService.PostGrpcServiceClient posts,
    UserGrpcService.UserGrpcServiceClient users,
    RoleGrpcService.RoleGrpcServiceClient roles,
    SiteLookup lookup,
    ToolContext context)
{
    /// <param name="certain">For changes: a post whose title is only similar is not accepted.</param>
    public async Task<PostDto> PostAsync(string text, CancellationToken cancellationToken, bool certain = false)
    {
        // Staff without access to posts still find the published ones.
        if (!context.CanRead("posts")) return await lookup.PostAsync(text, cancellationToken, certain);

        if (SiteLookup.AdminPostId(text) is { } id && await ToolCall.FindAsync(posts.GetPostAsync(
            new PostLookup { Id = id }, cancellationToken: cancellationToken)) is { } direct) return direct.Post;
        var slug = SiteLookup.SlugOf(text);
        if (slug.Length == 0) throw new McpException("post must be the title, slug or link of a post.");
        return await SiteLookup.PostByTitleAsync(slug, async allWords => (await ToolCall.RunAsync(posts.ListPostsAsync(
            new PostParams { Search = slug.Replace('-', ' '), MatchAllWords = allWords, Limit = 50 },
            cancellationToken: cancellationToken))).Posts, certain);
    }

    /// <summary>An account by name, username or e-mail address.</summary>
    public async Task<UserProfileMessage> UserAsync(string text, CancellationToken cancellationToken)
    {
        var wanted = text.Trim();
        // The search returns the newest accounts first, so the looser one may leave the right account out. It only helps with a wrong word.
        var found = await SearchAsync(true);
        if (found.Count == 0) found = await SearchAsync(false);
        // "an@site.example" must not find "van.an@site.example".
        var match = wanted.IndexOf('@') > 0
            ? found.FirstOrDefault(item => string.Equals(item.Email, wanted, StringComparison.OrdinalIgnoreCase))
            : found.FirstOrDefault(item => string.Equals(item.Username, wanted.TrimStart('@'), StringComparison.OrdinalIgnoreCase))
                ?? NameMatch.Certain(found, wanted, "account", item => item.DisplayName, item => item.Username);
        return match ?? throw NameMatch.NotFound("account", text, found.Select(item => item.DisplayName), certain: true);

        async Task<IReadOnlyList<UserProfileMessage>> SearchAsync(bool allWords) => (await ToolCall.RunAsync(users.GetUsersAsync(
            new UserParams { Search = wanted.TrimStart('@'), MatchAllWords = allWords, Limit = 50 }, cancellationToken: cancellationToken))).Users;
    }

    public async Task<RoleProfileMessage> RoleAsync(string name, CancellationToken cancellationToken)
    {
        // A similar name could be a role that may do everything.
        var all = (await ListRolesAsync(cancellationToken)).Roles;
        return NameMatch.Certain(all, name, "role", item => item.Name, item => item.Code)
            ?? throw NameMatch.NotFound("role", name, all.Select(item => item.Name), certain: true);
    }

    public Task<RoleCatalog> ListRolesAsync(CancellationToken cancellationToken) =>
        ToolCall.RunAsync(roles.GetRolesAsync(new RoleParams { Limit = 100 }, cancellationToken: cancellationToken));
}
