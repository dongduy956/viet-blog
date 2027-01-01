using System.ComponentModel;
using System.Net.Mail;
using System.Security.Cryptography;
using Assistant.Application.Tools.Admin;
using Contracts.Protos.Auth;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

public sealed record CreateUser(string Name, string Username, string Email, string Bio, long[] RoleIds);

/// <summary>Null keeps what the account has at the moment of confirming.</summary>
public sealed record UpdateUser(
    long Id, string? Name, string? Username, string? Email, string? Bio, bool? Active, long[] AddRoleIds, long[] RemoveRoleIds);

public sealed record DeleteUsers(long[] Ids);

[McpServerToolType]
public sealed class UserActions(
    UserGrpcService.UserGrpcServiceClient users,
    StaffLookup staffLookup,
    ToolContext context) : IActionHandler<CreateUser>, IActionHandler<UpdateUser>, IActionHandler<DeleteUsers>
{
    private const int MaxUsers = 20;
    private const int MaxEmail = 50;
    private const int MaxUsername = 30;
    private const int PasswordLength = 14;
    // Without letters and digits that look alike.
    private const string PasswordCharacters = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";

    [McpServerTool(Name = "admin_users_create", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("users", 2)]
    [Description("Creates an account. Use when staff ask for it: \"tạo tài khoản cho ...\", \"thêm người dùng\". Needs a name and an e-mail " +
        "address. A first password is made up and shown only to the person asking after they confirm; never ask for one.")]
    public async Task<ToolResult<string>> CreateAsync(
        [Description("Full name")] string name,
        [Description("E-mail address")] string email,
        [Description("Username. Taken from the e-mail address when left out.")] string? username = null,
        [Description("Names of the roles to give, such as Editor")] string[]? roles = null,
        [Description("Short text about the person")] string? bio = null,
        CancellationToken cancellationToken = default)
    {
        var address = Email(ToolInput.Required(email, "email", MaxEmail));
        var login = Username(ToolInput.Optional(username, "username", MaxUsername) ??
            address[..Math.Min(address.IndexOf('@'), MaxUsername)]);
        var displayName = ToolInput.Required(name, "name", 150);
        if (roles is { Length: > 0 })
        {
            context.Require("users", 4);
            context.Require("roles", 4);
        }
        var given = await RolesAsync(roles, cancellationToken);
        return Proposal.Of(
            context.Pick($"Tạo tài khoản: {displayName}", $"Create account: {displayName}"),
            [
                Proposal.Line("Email", address),
                Proposal.Line(context.Pick("Tên đăng nhập", "Username"), login),
                Proposal.Line(context.Pick("Vai trò", "Roles"), given.Count > 0 ? Names(given) : context.Pick("Người đọc, chưa có vai trò", "Reader, no role")),
                Proposal.Line(context.Pick("Giới thiệu", "Bio"), bio?.Trim()),
                context.Pick("Mật khẩu đầu tiên hiện ra sau khi bạn xác nhận. Hệ thống không gửi email mời.",
                    "The first password appears after you confirm. No invitation e-mail is sent.")
            ],
            new CreateUser(displayName, login, address, bio?.Trim() ?? string.Empty, given.Select(role => role.Id).ToArray()));
    }

    [McpServerTool(Name = "admin_users_update", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("users", 4)]
    [Description("Changes one account: lock it (\"khóa tài khoản\"), unlock it (\"mở khóa\"), give or take roles (\"gán vai trò\", \"cho làm biên " +
        "tập viên\", \"gỡ vai trò\"), or edit name, username, e-mail and bio. Anything left out stays as it is. Passwords cannot be changed here.")]
    public async Task<ToolResult<string>> UpdateAsync(
        [Description("Name, username or e-mail address of the account")] string user,
        [Description("false = lock, true = unlock")] bool? active = null,
        [Description("Names of roles to give")] string[]? addRoles = null,
        [Description("Names of roles to take away")] string[]? removeRoles = null,
        [Description("New full name")] string? name = null,
        [Description("New username")] string? username = null,
        [Description("New e-mail address")] string? email = null,
        [Description("New bio")] string? bio = null,
        CancellationToken cancellationToken = default)
    {
        if (addRoles is { Length: > 0 } || removeRoles is { Length: > 0 }) context.Require("roles", 4);
        var found = await staffLookup.UserAsync(user, cancellationToken);
        if (active == false && found.Id == context.User.UserId)
            throw new McpException("People cannot lock the account they are signed in with.");
        var given = await RolesAsync(addRoles, cancellationToken);
        var taken = await RolesAsync(removeRoles, cancellationToken);
        var newName = ToolInput.Optional(name, "name", 150);
        var newUsername = ToolInput.Optional(username, "username", MaxUsername) is { } login ? Username(login) : null;
        var newEmail = ToolInput.Optional(email, "email", MaxEmail) is { } address ? Email(address) : null;
        var newBio = ToolInput.Optional(bio, "bio", 2000);
        var changes = new[]
        {
            active switch
            {
                true => context.Pick("Mở khóa, đăng nhập lại được", "Unlock, can sign in again"),
                false => context.Pick("Khóa, không đăng nhập mới được nữa. Phiên đang mở sẽ hết trong khoảng 15 phút.",
                    "Lock, can no longer sign in. A session that is already open ends within about 15 minutes."),
                _ => null
            },
            Proposal.Line(context.Pick("Thêm vai trò", "Give roles"), Names(given)),
            Proposal.Line(context.Pick("Gỡ vai trò", "Take away roles"), Names(taken)),
            Proposal.Change(context.Pick("Họ tên", "Name"), found.DisplayName, newName),
            Proposal.Change(context.Pick("Tên đăng nhập", "Username"), found.Username, newUsername),
            Proposal.Change("Email", found.Email, newEmail),
            Proposal.Line(context.Pick("Giới thiệu mới", "New bio"), newBio)
        };
        if (changes.All(change => change == null)) throw new McpException("Say what to change, for example active or addRoles.");
        return Proposal.Of(
            context.Pick($"Sửa tài khoản: {NameOf(found)}", $"Update account: {NameOf(found)}"),
            [Proposal.Line(context.Pick("Tài khoản", "Account"), $"{found.Username}, {found.Email}"), .. changes],
            new UpdateUser(found.Id, newName, newUsername, newEmail, newBio, active,
                given.Select(role => role.Id).ToArray(), taken.Select(role => role.Id).ToArray()),
            dangerous: active == false || given.Count > 0);
    }

    [McpServerTool(Name = "admin_users_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("users", 8)]
    [Description("Deletes accounts for good. Use when staff ask for it: \"xóa tài khoản\", \"xóa người dùng\". To only keep someone from signing in " +
        "use admin_users_update with active false.")]
    public async Task<ToolResult<string>> DeleteAsync(
        [Description("Names, usernames or e-mail addresses, 1 to 20")] string[] users,
        CancellationToken cancellationToken = default)
    {
        if (users.Length is 0 or > MaxUsers) throw new McpException($"users must hold 1 to {MaxUsers} accounts.");
        var found = new List<UserProfileMessage>();
        foreach (var user in users) found.Add(await staffLookup.UserAsync(user, cancellationToken));
        found = found.DistinctBy(user => user.Id).ToList();
        if (found.Any(user => user.Id == context.User.UserId))
            throw new McpException("People cannot delete the account they are signed in with.");
        return Proposal.Of(
            found.Count == 1 ? context.Pick($"Xóa tài khoản: {NameOf(found[0])}", $"Delete account: {NameOf(found[0])}")
                : context.Pick($"Xóa {Count(found.Count)}", $"Delete {Count(found.Count)}"),
            [
                .. found.Select(user => $"{user.DisplayName} ({user.Username}, {user.Email})"),
                context.Pick("Không khôi phục được, email và tên đăng nhập cũng không dùng lại được.",
                    "This cannot be undone, and the e-mail address and username cannot be used again.")
            ],
            new DeleteUsers(found.Select(user => user.Id).ToArray()), dangerous: true);
    }

    public async Task<ActionOutcome> RunAsync(CreateUser command, CancellationToken cancellationToken)
    {
        var password = RandomNumberGenerator.GetString(PasswordCharacters, PasswordLength);
        var created = await ToolCall.RunAsync(users.CreateUserAsync(new UserCreation
        {
            Email = command.Email,
            Username = command.Username,
            DisplayName = command.Name,
            Password = password,
            Bio = command.Bio,
            ActorId = context.User.UserId
        }, cancellationToken: cancellationToken));
        var message = context.Pick($"Đã tạo tài khoản {command.Name}.", $"Created the account {command.Name}.");
        var partial = false;
        if (command.RoleIds.Length > 0)
        {
            try
            {
                await ToolCall.RunAsync(users.UpsertRolesAsync(
                    new UserRoleUpsert { UserId = created.Id, RoleIds = { command.RoleIds } }, cancellationToken: cancellationToken));
            }
            // The account exists by now, so the password must still reach the person.
            catch (ServiceFailureException failure)
            {
                var reason = ActionRunner.Explain(failure, context.Culture);
                message += context.Pick($" Vai trò thì chưa gán được: {reason}", $" The roles could not be given: {reason}");
                partial = true;
            }
        }
        return new(message, Page(), password, partial);
    }

    public async Task<ActionOutcome> RunAsync(UpdateUser command, CancellationToken cancellationToken)
    {
        var current = await ToolCall.RunAsync(users.GetUserAsync(new UserLookup { Id = command.Id }, cancellationToken: cancellationToken));
        var name = command.Name ?? current.DisplayName;
        var editsProfile = command.Name != null || command.Username != null || command.Email != null || command.Bio != null || command.Active != null;
        if (editsProfile)
            await ToolCall.RunAsync(users.UpdateUserAsync(new UserUpdate
            {
                Id = command.Id,
                DisplayName = command.Name ?? string.Empty,
                Username = command.Username ?? string.Empty,
                Email = command.Email ?? string.Empty,
                Bio = command.Bio ?? string.Empty,
                // The service replaces this one.
                IsActive = command.Active ?? current.IsActive,
                ActorId = context.User.UserId
            }, cancellationToken: cancellationToken));
        if (command.AddRoleIds.Length + command.RemoveRoleIds.Length > 0)
        {
            try
            {
                await ToolCall.RunAsync(users.UpsertRolesAsync(new UserRoleUpsert
                {
                    UserId = command.Id,
                    RoleIds =
                    {
                        current.Roles.Concat(current.InactiveRoles).Select(role => role.Id).Except(command.RemoveRoleIds).Union(command.AddRoleIds)
                    }
                }, cancellationToken: cancellationToken));
            }
            catch (ServiceFailureException failure) when (editsProfile)
            {
                var reason = ActionRunner.Explain(failure, context.Culture);
                return new(context.Pick($"Đã sửa tài khoản {name} nhưng chưa đổi được vai trò: {reason}",
                    $"Updated the account {name}, but the roles could not be changed: {reason}"), Page(), Partial: true);
            }
        }
        return new(context.Pick($"Đã sửa tài khoản {name}.", $"Updated the account {name}."), Page());
    }

    public async Task<ActionOutcome> RunAsync(DeleteUsers command, CancellationToken cancellationToken)
    {
        var result = await ToolCall.RunAsync(users.DeleteUsersAsync(
            new BatchDeletion { Ids = { command.Ids } }, cancellationToken: cancellationToken));
        return new(context.Pick($"Đã xóa {Count(result.DeletedCount)}.", $"Deleted {Count(result.DeletedCount)}."), Page());
    }

    private async Task<List<RoleProfileMessage>> RolesAsync(string[]? names, CancellationToken cancellationToken)
    {
        var found = new List<RoleProfileMessage>();
        foreach (var name in names ?? []) found.Add(await staffLookup.RoleAsync(name, cancellationToken));
        return found.DistinctBy(role => role.Id).ToList();
    }

    internal static string Email(string value) =>
        MailAddress.TryCreate(value, out var address) && address.Address == value && address.Host.Contains('.')
            ? value : throw new McpException("email is not a valid address. Ask the person to check it.");

    internal static string Username(string value) => value.Any(char.IsWhiteSpace)
        ? throw new McpException("username must not contain spaces. Ask the person for another one.")
        : value;

    private static string NameOf(UserProfileMessage user) => user.DisplayName.Length > 0 ? user.DisplayName : user.Username;

    private static string Names(IEnumerable<RoleProfileMessage> roles) => string.Join(", ", roles.Select(role => role.Name));

    private string Count(long count) => ToolText.Count(count, "tài khoản", count == 1 ? "account" : "accounts", context.Culture);

    private ToolReference Page() => new(context.Pick("Quản lý người dùng", "Users"), "/admin/users", string.Empty);
}
