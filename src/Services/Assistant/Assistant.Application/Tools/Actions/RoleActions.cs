using System.ComponentModel;
using System.Text.RegularExpressions;
using Assistant.Application.Tools.Admin;
using Contracts.Protos.Auth;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

/// <param name="Grant">Permissions such as posts:create.</param>
public sealed record CreateRole(string Name, string Code, string Description, string[] Grant);

/// <summary>Null keeps what the role has at the moment of confirming.</summary>
public sealed record UpdateRole(long Id, string? Name, string? Description, bool? Active, string[] Grant, string[] Revoke);

public sealed record DeleteRoles(long[] Ids);

[McpServerToolType]
public sealed partial class RoleActions(
    RoleGrpcService.RoleGrpcServiceClient roles,
    PermissionGrpcService.PermissionGrpcServiceClient permissions,
    StaffLookup staffLookup,
    ToolContext context) : IActionHandler<CreateRole>, IActionHandler<UpdateRole>, IActionHandler<DeleteRoles>
{
    private const string PermissionsDescription =
        "module:action, for example posts:create. Modules: posts, categories, tags, series, media, short_links, comments, users, roles, notifications, " +
        "settings. Actions: read, create, update, delete, and publish for posts only. module:all means every action.";

    [McpServerTool(Name = "admin_roles_create", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("roles", 2)]
    [Description("Creates a role, with permissions if the person names some. Use when staff ask for it: \"tạo vai trò\", \"thêm nhóm quyền\".")]
    public async Task<ToolResult<string>> CreateAsync(
        [Description("Name of the role")] string name,
        [Description("What the role is for")] string? description = null,
        [Description("Permissions to give. " + PermissionsDescription)] string[]? grant = null,
        [Description("Code in capital letters and underscores such as CONTENT_LEAD. Made from the name when left out.")] string? code = null,
        CancellationToken cancellationToken = default)
    {
        var title = ToolInput.Required(name, "name", 150);
        var roleCode = NotCode().Replace(Slug.From(string.IsNullOrWhiteSpace(code) ? title : code).ToUpperInvariant(), "_").Trim('_');
        if (roleCode.Length == 0) throw new McpException("code must contain letters.");
        if (grant is { Length: > 0 }) context.Require("roles", 4);
        var given = await ExpandAsync(0, grant, cancellationToken);
        RequireHeld(given);
        return Proposal.Of(
            context.Pick($"Tạo vai trò: {title}", $"Create role: {title}"),
            [
                Proposal.Line(context.Pick("Mã", "Code"), roleCode),
                Proposal.Line(context.Pick("Mô tả", "Description"), description?.Trim()),
                Proposal.Line(context.Pick("Quyền", "Permissions"), given.Count > 0 ? Describe(given) : context.Pick("chưa có quyền nào", "none yet"))
            ],
            new CreateRole(title, roleCode, description?.Trim() ?? string.Empty, Keys(given)));
    }

    [McpServerTool(Name = "admin_roles_update", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("roles", 4)]
    [Description("Changes what a role may do (\"cấp quyền\", \"thu hồi quyền\", \"cho biên tập viên được xóa bài\"), its name or description, or " +
        "switches it off and on. Everybody with the role is affected. To give a role to a person use admin_users_update.")]
    public async Task<ToolResult<string>> UpdateAsync(
        [Description("Name of the role")] string role,
        [Description("Permissions to give. " + PermissionsDescription)] string[]? grant = null,
        [Description("Permissions to take away, written the same way")] string[]? revoke = null,
        [Description("New name")] string? name = null,
        [Description("New description")] string? description = null,
        [Description("false = switch off, true = switch on")] bool? active = null,
        CancellationToken cancellationToken = default)
    {
        var found = await ChangeableAsync(role, cancellationToken);
        var given = await ExpandAsync(found.Id, grant, cancellationToken);
        RequireHeld(given);
        var taken = await ExpandAsync(found.Id, revoke, cancellationToken);
        var newName = ToolInput.Optional(name, "name", 150);
        var text = ToolInput.Optional(description, "description", 500);
        var changes = new[]
        {
            Proposal.Line(context.Pick("Cấp thêm quyền", "Give"), Describe(given)),
            Proposal.Line(context.Pick("Thu hồi quyền", "Take away"), Describe(taken)),
            Proposal.Change(context.Pick("Tên", "Name"), found.Name, newName),
            Proposal.Line(context.Pick("Mô tả mới", "New description"), text),
            active switch { true => context.Pick("Bật lại", "Switch on"), false => context.Pick("Tắt vai trò", "Switch off"), _ => null }
        };
        if (changes.All(change => change == null)) throw new McpException("Say what to change, for example grant or active.");
        return Proposal.Of(
            context.Pick($"Sửa vai trò: {found.Name}", $"Update role: {found.Name}"),
            [.. changes, context.Pick("Áp dụng cho mọi người đang giữ vai trò này.", "Applies to everybody who has this role.")],
            new UpdateRole(found.Id, newName, text, active, Keys(given), Keys(taken)), dangerous: true);
    }

    [McpServerTool(Name = "admin_roles_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("roles", 8)]
    [Description("Deletes roles. Use when staff ask for it: \"xóa vai trò\". People with the role lose its permissions.")]
    public async Task<ToolResult<string>> DeleteAsync(
        [Description("Names of the roles")] string[] roles,
        CancellationToken cancellationToken = default)
    {
        if (roles.Length is 0 or > 20) throw new McpException("roles must hold 1 to 20 names.");
        var found = new List<RoleProfileMessage>();
        foreach (var role in roles) found.Add(await ChangeableAsync(role, cancellationToken));
        found = found.DistinctBy(role => role.Id).ToList();
        return Proposal.Of(
            found.Count == 1 ? context.Pick($"Xóa vai trò: {found[0].Name}", $"Delete role: {found[0].Name}")
                : context.Pick($"Xóa {found.Count} vai trò", $"Delete {found.Count} roles"),
            [
                .. found.Count == 1 ? [] : found.Select(role => role.Name),
                context.Pick("Người đang giữ vai trò sẽ mất các quyền này. Không khôi phục được.",
                    "People with the role lose its permissions. This cannot be undone.")
            ],
            new DeleteRoles(found.Select(role => role.Id).ToArray()), dangerous: true);
    }

    public async Task<ActionOutcome> RunAsync(CreateRole command, CancellationToken cancellationToken)
    {
        var created = (await ToolCall.RunAsync(roles.CreateRoleAsync(new RoleCreation
        {
            Code = command.Code, Name = command.Name, Description = command.Description
        }, cancellationToken: cancellationToken))).Role;
        var message = context.Pick($"Đã tạo vai trò {command.Name}.", $"Created the role {command.Name}.");
        var partial = false;
        try
        {
            await SavePermissionsAsync(created.Id, command.Grant, [], cancellationToken);
        }
        catch (ServiceFailureException failure)
        {
            var reason = ActionRunner.Explain(failure, context.Culture);
            message += context.Pick($" Quyền thì chưa cấp được: {reason}", $" The permissions could not be given: {reason}");
            partial = true;
        }
        return new(message, Page(), Partial: partial);
    }

    public async Task<ActionOutcome> RunAsync(UpdateRole command, CancellationToken cancellationToken)
    {
        var current = (await ToolCall.RunAsync(roles.GetRoleAsync(new RoleLookup { Id = command.Id }, cancellationToken: cancellationToken))).Role;
        if (current.IsSystem) throw ProtectedRole(current);
        var editsRole = command.Name != null || command.Description != null || command.Active != null;
        if (editsRole)
            await ToolCall.RunAsync(roles.UpdateRoleAsync(new RoleUpdate
            {
                Id = command.Id,
                Name = command.Name ?? string.Empty,
                Description = command.Description ?? string.Empty,
                // The service replaces this one.
                IsActive = command.Active ?? current.IsActive
            }, cancellationToken: cancellationToken));
        var name = command.Name ?? current.Name;
        try
        {
            await SavePermissionsAsync(command.Id, command.Grant, command.Revoke, cancellationToken);
        }
        catch (ServiceFailureException failure) when (editsRole)
        {
            var reason = ActionRunner.Explain(failure, context.Culture);
            return new(context.Pick($"Đã sửa vai trò {name} nhưng chưa đổi được quyền: {reason}",
                $"Updated the role {name}, but its permissions could not be changed: {reason}"), Page(), Partial: true);
        }
        return new(context.Pick($"Đã sửa vai trò {name}. Quyền mới có hiệu lực sau khi họ đăng nhập lại, hoặc trong khoảng 15 phút.",
            $"Updated the role {name}. New permissions apply after signing in again, or within about 15 minutes."), Page());
    }

    public async Task<ActionOutcome> RunAsync(DeleteRoles command, CancellationToken cancellationToken)
    {
        // The service refuses built-in roles too, but without naming the role.
        foreach (var id in command.Ids)
        {
            var role = (await ToolCall.RunAsync(roles.GetRoleAsync(new RoleLookup { Id = id }, cancellationToken: cancellationToken))).Role;
            if (role.IsSystem) throw ProtectedRole(role);
        }
        var result = await ToolCall.RunAsync(roles.DeleteRolesAsync(
            new BatchDeletion { Ids = { command.Ids } }, cancellationToken: cancellationToken));
        return new(context.Pick($"Đã xóa {result.DeletedCount} vai trò.",
            $"Deleted {result.DeletedCount} {(result.DeletedCount == 1 ? "role" : "roles")}."), Page());
    }

    // Saving a module replaces all its permissions, so the ones it has now are kept.
    private async Task SavePermissionsAsync(long roleId, string[] grant, string[] revoke, CancellationToken cancellationToken)
    {
        if (grant.Length + revoke.Length == 0) return;
        var current = await ModulesAsync(roleId, cancellationToken);
        var request = new RolePermissionUpsert { RoleId = roleId };
        foreach (var module in current)
        {
            var changed = module.Actions.Any(action => grant.Contains(Key(module, action)) || revoke.Contains(Key(module, action)));
            if (!changed) continue;
            request.Modules.Add(new ModulePermissionInputMessage
            {
                ModuleId = module.ModuleId,
                Actions =
                {
                    module.Actions.Select(action => new ActionPermissionInputMessage
                    {
                        ActionCode = action.ActionCode,
                        IsGranted = !revoke.Contains(Key(module, action)) && (action.PermissionMask > 0 || grant.Contains(Key(module, action)))
                    })
                }
            });
        }
        await ToolCall.RunAsync(permissions.UpsertRolePermissionsAsync(request, cancellationToken: cancellationToken));
    }

    private async Task<List<(ModulePermissionMessage Module, ActionPermissionMessage Action)>> ExpandAsync(
        long roleId, string[]? wanted, CancellationToken cancellationToken)
    {
        if (wanted is not { Length: > 0 }) return [];
        var available = (await ModulesAsync(roleId, cancellationToken))
            .SelectMany(module => module.Actions.Select(action => (Module: module, Action: action))).ToList();
        return wanted.SelectMany(text =>
        {
            var parts = text.Trim().ToLowerInvariant().Split(':');
            var matches = parts.Length != 2 ? [] : available.Where(item =>
                string.Equals(item.Module.ModuleCode, parts[0], StringComparison.OrdinalIgnoreCase) &&
                (parts[1] == "all" || string.Equals(item.Action.ActionCode, parts[1], StringComparison.OrdinalIgnoreCase))).ToList();
            return matches.Count > 0 ? matches : throw new McpException(
                $"\"{PersonalData.Redact(text)}\" is not a permission. Available: {string.Join(", ", available.Select(item => Key(item.Module, item.Action)))}.");
        }).Distinct().ToList();
    }

    // The service refuses this too, but only after the person has confirmed.
    private void RequireHeld(IEnumerable<(ModulePermissionMessage Module, ActionPermissionMessage Action)> given)
    {
        var missing = Keys(given.Where(item => item.Action.PermissionMask == 0 &&
            !context.User.HasPermission($"{item.Module.ModuleCode}:{item.Action.ActionBitValue}")));
        if (missing.Length > 0)
            throw new McpException("People can only give permissions that they have themselves, and the person asking does not have " +
                $"{string.Join(", ", missing)}. Tell them so and suggest asking an administrator.");
    }

    private async Task<IReadOnlyList<ModulePermissionMessage>> ModulesAsync(long roleId, CancellationToken cancellationToken) =>
        (await ToolCall.RunAsync(permissions.GetModulePermissionsAsync(
            new ModuleParams { RoleId = roleId }, cancellationToken: cancellationToken))).Modules;

    private async Task<RoleProfileMessage> ChangeableAsync(string name, CancellationToken cancellationToken)
    {
        var role = await staffLookup.RoleAsync(name, cancellationToken);
        return role.IsSystem ? throw ProtectedRole(role) : role;
    }

    private McpException ProtectedRole(RoleProfileMessage role) => new(context.Pick(
        $"Vai trò {role.Name} là vai trò hệ thống nên không sửa hay xóa được.", $"{role.Name} is a built-in role and cannot be changed or deleted."));

    private static string Key(ModulePermissionMessage module, ActionPermissionMessage action) => $"{module.ModuleCode}:{action.ActionCode}";

    private static string[] Keys(IEnumerable<(ModulePermissionMessage Module, ActionPermissionMessage Action)> items) =>
        items.Select(item => Key(item.Module, item.Action)).ToArray();

    // "Posts: Read, Create; Tags: Read"
    private static string Describe(IEnumerable<(ModulePermissionMessage Module, ActionPermissionMessage Action)> items) => string.Join("; ", items
        .GroupBy(item => item.Module.ModuleName)
        .Select(module => $"{module.Key}: {string.Join(", ", module.Select(item => item.Action.ActionName))}"));

    private ToolReference Page() => new(context.Pick("Vai trò và phân quyền", "Roles and permissions"), "/admin/permissions", string.Empty);

    [GeneratedRegex("[^A-Z]+")]
    private static partial Regex NotCode();
}
