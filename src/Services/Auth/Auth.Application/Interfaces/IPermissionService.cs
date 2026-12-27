using Contracts.Protos.Auth;
using Contracts.Results;

namespace Auth.Application.Interfaces;

public interface IPermissionService
{
    Task<ServiceResult<ModulePermissions>> GetModulePermissionsAsync(
        ModuleParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ModulePermissions>> GetUserPermissionsAsync(
        UserIdentity request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UpsertRolePermissionsResult>> UpsertRolePermissionsAsync(
        RolePermissionUpsert request,
        CancellationToken cancellationToken = default);
}
