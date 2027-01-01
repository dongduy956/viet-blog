using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Protos.Auth;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;

namespace Auth.Application.Services;

public class PermissionService(IAuthUnitOfWork uow) : IPermissionService
{
    public async Task<ServiceResult<ModulePermissions>> GetModulePermissionsAsync(
        ModuleParams request,
        CancellationToken cancellationToken = default)
    {
        var modules = await uow.Modules.GetActiveOrderedAsync(cancellationToken);
        var actionsByModule = await uow.ModuleActions.GetActiveGroupedByModuleAsync(cancellationToken);
        var permissionsByModule = await uow.RolePermissions.GetPermissionMaskByRoleIdAsync(request.RoleId, cancellationToken);
        var grantAllPermissions = await uow.Roles.Query()
            .AsNoTracking()
            .Where(role => role.Id == request.RoleId && role.IsActive && role.DeletedAt == null)
            .Select(role => role.GrantAllPermissions)
            .FirstOrDefaultAsync(cancellationToken);

        var response = new ModulePermissions();
        foreach (var module in modules)
        {
            actionsByModule.TryGetValue(module.Id, out var actions);
            actions ??= [];
            var mask = grantAllPermissions
                ? actions.Aggregate(0L, (value, action) => value | action.ActionBitValue)
                : permissionsByModule.GetValueOrDefault(module.Id, 0L);
            response.Modules.Add(ToMessage(module, actions, mask, mask > 0 ? [request.RoleId] : []));
        }

        return ServiceResult<ModulePermissions>.Success(response);
    }

    public async Task<ServiceResult<ModulePermissions>> GetUserPermissionsAsync(
        UserIdentity request,
        CancellationToken cancellationToken = default)
    {
        var modules = await uow.Modules.GetActiveOrderedAsync(cancellationToken);
        var actionsByModule = await uow.ModuleActions.GetActiveGroupedByModuleAsync(cancellationToken);
        var permissionsByModuleCode = await uow.RolePermissions.GetPermissionMaskByUserIdAsync(request.UserId, cancellationToken);
        var assignedRoles = await uow.Users.Query()
            .AsNoTracking()
            .Where(user => user.Id == request.UserId && user.DeletedAt == null)
            .SelectMany(user => user.UserRoles)
            .Where(userRole => userRole.Role.IsActive && userRole.Role.DeletedAt == null)
            .Select(userRole => new
            {
                userRole.RoleId,
                userRole.Role.GrantAllPermissions
            })
            .ToListAsync(cancellationToken);

        var assignedRoleIds = assignedRoles.Select(role => role.RoleId).ToList();
        var explicitRolePermissions = assignedRoleIds.Count == 0
            ? []
            : await uow.RolePermissions.Query()
                .AsNoTracking()
                .Where(rolePermission => assignedRoleIds.Contains(rolePermission.RoleId))
                .Select(rolePermission => new UserRolePermissionInfo(
                    rolePermission.RoleId,
                    rolePermission.ModuleId,
                    rolePermission.PermissionMask))
                .ToListAsync(cancellationToken);
        var grantAllRoleIds = assignedRoles
            .Where(role => role.GrantAllPermissions)
            .Select(role => role.RoleId)
            .ToList();

        var response = new ModulePermissions();
        foreach (var module in modules)
        {
            actionsByModule.TryGetValue(module.Id, out var actions);
            actions ??= [];
            var mask = permissionsByModuleCode.GetValueOrDefault(module.Code, 0L);
            var availableMask = actions.Aggregate(0L, (value, action) => value | action.ActionBitValue);
            var grantingRoleIds = explicitRolePermissions
                .Where(permission => permission.ModuleId == module.Id &&
                    (permission.PermissionMask & availableMask) != 0)
                .Select(permission => permission.RoleId)
                .Concat(grantAllRoleIds)
                .Distinct()
                .OrderBy(id => id)
                .ToList();
            response.Modules.Add(ToMessage(module, actions, mask, grantingRoleIds));
        }

        return ServiceResult<ModulePermissions>.Success(response);
    }

    public async Task<ServiceResult<UpsertRolePermissionsResult>> UpsertRolePermissionsAsync(
        RolePermissionUpsert request,
        CancellationToken cancellationToken = default)
    {
        var role = await uow.Roles.Query().AsNoTracking().FirstOrDefaultAsync(
            item => item.Id == request.RoleId && item.DeletedAt == null,
            cancellationToken);
        if (role == null)
            return ServiceResult<UpsertRolePermissionsResult>.Failure(
                ServiceError.NotFound("Role not found", "role_not_found"));
        if (role.IsSystem)
            return ServiceResult<UpsertRolePermissionsResult>.Failure(RoleService.SystemRoleReadOnly);

        var actionsByModule = await uow.ModuleActions.GetActiveGroupedByModuleAsync(cancellationToken);
        var existingRolePermissions = await uow.RolePermissions.Query()
            .Where(rolePermission => rolePermission.RoleId == request.RoleId)
            .ToListAsync(cancellationToken);
        var anyChange = false;

        foreach (var moduleInput in request.Modules)
        {
            if (!actionsByModule.TryGetValue(moduleInput.ModuleId, out var availableActions))
                continue;

            var newMask = MaskOf(moduleInput, availableActions);
            var existing = existingRolePermissions.FirstOrDefault(item => item.ModuleId == moduleInput.ModuleId);
            if (newMask > 0)
            {
                if (existing != null)
                {
                    if (existing.PermissionMask == newMask) continue;
                    existing.PermissionMask = newMask;
                    anyChange = true;
                }
                else
                {
                    await uow.RolePermissions.AddAsync(new RolePermissionEntity
                    {
                        RoleId = request.RoleId,
                        ModuleId = moduleInput.ModuleId,
                        PermissionMask = newMask
                    }, cancellationToken);
                    anyChange = true;
                }
            }
            else if (existing != null)
            {
                await uow.RolePermissions.DeleteAsync(existing, cancellationToken);
                anyChange = true;
            }
        }

        if (anyChange)
            await uow.SaveChangesAsync(cancellationToken);

        return ServiceResult<UpsertRolePermissionsResult>.Success(
            new UpsertRolePermissionsResult { Success = anyChange });
    }

    internal static long MaskOf(ModulePermissionInputMessage input, IEnumerable<ModuleActionInfo> available)
    {
        var bits = available.ToDictionary(action => action.ActionCode, action => action.ActionBitValue);
        return input.Actions.Where(action => action.IsGranted)
            .Aggregate(0L, (mask, action) => mask | bits.GetValueOrDefault(action.ActionCode));
    }

    private static ModulePermissionMessage ToMessage(
        ModuleEntity module,
        IReadOnlyCollection<ModuleActionInfo> actions,
        long mask,
        IEnumerable<long> grantingRoleIds)
    {
        var message = new ModulePermissionMessage
        {
            ModuleId = module.Id,
            ModuleCode = module.Code,
            ModuleName = module.Name,
            ModuleDescription = module.Description ?? string.Empty
        };
        message.Actions.AddRange(actions.Select(action => new ActionPermissionMessage
        {
            ActionCode = action.ActionCode,
            ActionName = action.ActionName,
            ActionDescription = action.ActionDescription ?? string.Empty,
            ActionBitValue = action.ActionBitValue,
            PermissionMask = mask & action.ActionBitValue
        }));
        message.GrantingRoleIds.AddRange(grantingRoleIds);
        return message;
    }

    private sealed record UserRolePermissionInfo(long RoleId, long ModuleId, long PermissionMask);
}
