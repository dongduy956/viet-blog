using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Contracts.Protos.Auth;
using Contracts.Protos.Post;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Admin;

public sealed record StaffUser(string Name, string Username, bool Active, IReadOnlyList<string> Roles, string CreatedAt);

public sealed record StaffUserDetail(
    string Name, string Username, bool Active, bool EmailConfirmed, IReadOnlyList<string> Roles, string CreatedAt, string LastSignInAt,
    string Bio, long PublishedPosts, long PostViews, long Followers, IReadOnlyList<string>? Permissions);

public sealed record RoleItem(
    string Name, string Code, string Description, bool Active, bool System, string CreatedAt, IReadOnlyList<string>? Permissions);

[McpServerToolType]
public sealed class PeopleTools(
    UserGrpcService.UserGrpcServiceClient users,
    PermissionGrpcService.PermissionGrpcServiceClient permissions,
    StaffLookup staffLookup,
    SiteLookup lookup,
    ToolContext context)
{
    private const string NoContactDetails = "E-mail addresses are not available here. They are shown on the users page.";

    [McpServerTool(Name = "admin_users", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("users", 1)]
    [Description("Lists accounts, newest first, with roles and whether they are active. Use for \"who registered recently\" (\"ai mới đăng ký\"), " +
        "\"who has role ...\" (\"ai là biên tập viên\") and locked accounts (\"tài khoản bị khóa\"). For the number of accounts use admin_report " +
        "or admin_dashboard.")]
    public async Task<ToolResult<StaffUser>> UsersAsync(
        [Description("any, active or inactive = locked")]
        [AllowedValues("any", "active", "inactive")]
        string state = "any",
        [Description("Role name")] string? role = null,
        [Description("Part of the name or username")] string? search = null,
        [Description("Registered on or after this day, yyyy-MM-dd")] string? from = null,
        [Description("Registered on or before this day, yyyy-MM-dd")] string? to = null,
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(state, "state", "any", "active", "inactive");
        var request = new UserParams
        {
            Search = search?.Trim() ?? string.Empty,
            CreatedAtFrom = ToolInput.From(from),
            CreatedAtTo = ToolInput.To(to),
            Limit = ToolInput.Limit(limit)
        };
        if (state != "any") request.IsActive = state == "active";
        if (!string.IsNullOrWhiteSpace(role))
        {
            context.RequireRead("roles");
            request.RoleIds.Add((await staffLookup.RoleAsync(role, cancellationToken)).Id);
        }
        var catalog = await ToolCall.RunAsync(users.GetUsersAsync(request, cancellationToken: cancellationToken));
        return new(
            catalog.Users.Select(user => new StaffUser(
                PersonalData.Redact(user.DisplayName), PersonalData.Redact(user.Username), user.IsActive,
                user.Roles.Select(item => item.Name).ToList(), VietnamTime.Text(user.CreatedAt))).ToList(),
            [UsersPage()])
        {
            Note = $"{ContentTools.More(catalog.After.Length > 0)} {NoContactDetails}".Trim()
        };
    }

    [McpServerTool(Name = "admin_user_detail", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("users", 1)]
    [Description("One account in detail: roles, permissions, active or locked, registration, last sign-in (\"đăng nhập lần cuối\"), posts, " +
        "views and followers.")]
    public async Task<ToolResult<StaffUserDetail>> UserAsync(
        [Description("Name, username or e-mail address the person gave")] string user,
        CancellationToken cancellationToken = default)
    {
        var match = await staffLookup.UserAsync(user, cancellationToken);
        var detailCall = ToolCall.RunAsync(users.GetUserAsync(new UserLookup { Id = match.Id }, cancellationToken: cancellationToken));
        var figuresCall = lookup.OverviewAsync(new ContentOverviewQuery { AuthorId = match.Id }, cancellationToken);
        var profile = (await lookup.ProfilesAsync([match.Id], cancellationToken)).SingleOrDefault();
        var granted = context.CanRead("roles")
            ? Describe(await ToolCall.RunAsync(permissions.GetUserPermissionsAsync(
                new UserIdentity { UserId = match.Id }, cancellationToken: cancellationToken)))
            : null;
        var (detail, figures) = (await detailCall, await figuresCall);
        return new([new StaffUserDetail(
            PersonalData.Redact(detail.DisplayName), PersonalData.Redact(detail.Username), detail.IsActive, detail.IsEmailConfirmed,
            detail.Roles.Select(item => item.Name).ToList(), VietnamTime.Text(detail.CreatedAt), VietnamTime.Text(detail.LastLoginAt),
            PersonalData.Redact(detail.Bio, 500), figures.TotalPosts, figures.TotalViews, profile?.FollowerCount ?? 0, granted)], [UsersPage()])
        {
            Note = "An empty lastSignInAt means never signed in. " + NoContactDetails
        };
    }

    [McpServerTool(Name = "admin_roles", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("roles", 1)]
    [Description("Lists the roles, or shows what one role may do in each module. Use for \"which roles exist\" (\"có những vai trò nào\") and \"what " +
        "can an editor do\" (\"biên tập viên có quyền gì\").")]
    public async Task<ToolResult<RoleItem>> RolesAsync(
        [Description("Role name, to see its permissions. Leave out to list all roles.")] string? role = null,
        CancellationToken cancellationToken = default)
    {
        ToolReference[] references =
            [new(ToolText.Pick("Vai trò và phân quyền", "Roles and permissions", context.Culture), "/admin/permissions", string.Empty)];
        if (string.IsNullOrWhiteSpace(role))
        {
            var catalog = await staffLookup.ListRolesAsync(cancellationToken);
            return new(catalog.Roles.Select(item => ToItem(item, null)).ToList(), references)
            {
                Note = ContentTools.More(catalog.After.Length > 0)
            };
        }
        var found = await staffLookup.RoleAsync(role, cancellationToken);
        var modules = await ToolCall.RunAsync(permissions.GetModulePermissionsAsync(
            new ModuleParams { RoleId = found.Id }, cancellationToken: cancellationToken));
        return new([ToItem(found, Describe(modules))], references);
    }

    private static RoleItem ToItem(RoleProfileMessage role, IReadOnlyList<string>? granted) => new(
        role.Name, role.Code, role.Description, role.IsActive, role.IsSystem, VietnamTime.Text(role.CreatedAt), granted);

    // "posts: read, create"
    private static List<string> Describe(ModulePermissions response) => response.Modules
        .Select(module => (module.ModuleCode, Actions: module.Actions.Where(action => action.PermissionMask > 0).Select(action => action.ActionCode).ToList()))
        .Where(module => module.Actions.Count > 0)
        .Select(module => $"{module.ModuleCode}: {string.Join(", ", module.Actions)}")
        .ToList();

    private ToolReference UsersPage() =>
        new(ToolText.Pick("Quản lý người dùng", "Users", context.Culture), "/admin/users", string.Empty);
}
