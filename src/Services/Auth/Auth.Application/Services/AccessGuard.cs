using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;

namespace Auth.Application.Services;

/// <summary>
/// Keeps people from getting more rights than they were given. Accounts and roles with full access are changed only by a
/// person with full access: otherwise update rights on users are enough to take over an administrator, by changing the e-mail
/// address and resetting the password. For the same reason the e-mail address of any other account is changed only by a person
/// who has all of its permissions. And nobody gives a permission they do not have: otherwise update rights on roles are enough
/// to get all the others.
/// </summary>
public sealed class AccessGuard(IAuthUnitOfWork uow, ICurrentUser currentUser)
{
    public const string FullAccessRequiredCode = "full_access_required";
    public const string NotHeldCode = "permission_not_held";
    public const string StrongerAccountCode = "stronger_account";

    public static ServiceError FullAccessRequired { get; } = ServiceError.Forbidden(
        "Only a person with full access can change accounts and roles that have full access", FullAccessRequiredCode);

    public static ServiceError NotHeld { get; } = ServiceError.Forbidden(
        "You can only give permissions that you have yourself", NotHeldCode);

    public static ServiceError StrongerAccount { get; } = ServiceError.Forbidden(
        "Only a person who has every permission of this account can change its e-mail address", StrongerAccountCode);

    // A switched-off role counts too, because switching it on again gives full access back.
    public async Task<bool> MayChangeUsersAsync(
        IReadOnlyCollection<long> userIds,
        CancellationToken cancellationToken = default) =>
        currentUser.GrantAllPermissions || !await uow.Roles.Query().AnyAsync(
            role => role.GrantAllPermissions && role.DeletedAt == null &&
                role.UserRoles.Any(userRole => userIds.Contains(userRole.UserId)),
            cancellationToken);

    /// <summary>The address the account already has may always be sent along.</summary>
    public async Task<bool> MayChangeEmailAsync(long userId, string email, CancellationToken cancellationToken = default) =>
        currentUser.GrantAllPermissions || userId == currentUser.UserId || string.IsNullOrWhiteSpace(email) ||
        await uow.Users.Query().AnyAsync(user => user.Id == userId && user.Email == email, cancellationToken) ||
        await HoldsPermissionsOfAsync(
            uow.Roles.Query().Where(role => role.UserRoles.Any(userRole => userRole.UserId == userId)).Select(role => role.Id),
            cancellationToken);

    public async Task<bool> MayChangeRolesAsync(
        IReadOnlyCollection<long> roleIds,
        CancellationToken cancellationToken = default) =>
        currentUser.GrantAllPermissions || !await uow.Roles.Query().AnyAsync(
            role => role.GrantAllPermissions && role.DeletedAt == null && roleIds.Contains(role.Id),
            cancellationToken);

    /// <summary>Permissions the role already has may stay or go, whoever saves it.</summary>
    public async Task<bool> MayGivePermissionsAsync(
        RolePermissionUpsert request,
        CancellationToken cancellationToken = default)
    {
        if (currentUser.GrantAllPermissions) return true;
        var own = await uow.RolePermissions.GetPermissionMaskByUserIdAsync(currentUser.UserId, cancellationToken);
        var current = await uow.RolePermissions.GetPermissionMaskByRoleIdAsync(request.RoleId, cancellationToken);
        var actions = await uow.ModuleActions.GetActiveGroupedByModuleAsync(cancellationToken);
        var codes = (await uow.Modules.GetActiveOrderedAsync(cancellationToken)).ToDictionary(module => module.Id, module => module.Code);
        return request.Modules.Where(module => actions.ContainsKey(module.ModuleId)).All(module =>
        {
            var added = PermissionService.MaskOf(module, actions[module.ModuleId]) & ~current.GetValueOrDefault(module.ModuleId);
            return (added & ~own.GetValueOrDefault(codes[module.ModuleId])) == 0;
        });
    }

    /// <summary>Roles the account already has may stay, whoever saves it.</summary>
    public async Task<bool> MayGiveRolesAsync(
        long userId,
        IReadOnlyCollection<long> roleIds,
        CancellationToken cancellationToken = default) =>
        currentUser.GrantAllPermissions || await HoldsPermissionsOfAsync(
            uow.Roles.Query().Where(role => roleIds.Contains(role.Id) && role.UserRoles.All(userRole => userRole.UserId != userId))
                .Select(role => role.Id),
            cancellationToken);

    /// <summary>Everybody who has the role gets its permissions back.</summary>
    public async Task<bool> MaySwitchOnRoleAsync(long roleId, CancellationToken cancellationToken = default) =>
        currentUser.GrantAllPermissions || await HoldsPermissionsOfAsync(
            uow.Roles.Query().Where(role => role.Id == roleId && !role.IsActive).Select(role => role.Id),
            cancellationToken);

    private async Task<bool> HoldsPermissionsOfAsync(IQueryable<long> roleIds, CancellationToken cancellationToken) =>
        (await uow.RolePermissions.GetRolesBeyondAsync(
            currentUser.UserId, await roleIds.ToListAsync(cancellationToken), cancellationToken)).Count == 0;
}
