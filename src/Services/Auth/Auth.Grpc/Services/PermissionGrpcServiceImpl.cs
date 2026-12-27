using Auth.Application.Interfaces;
using Contracts.Protos.Auth;
using Contracts.Results;
using Grpc.Core;

namespace Auth.Grpc.Services;

public class PermissionGrpcServiceImpl(IPermissionService permissionService)
    : PermissionGrpcService.PermissionGrpcServiceBase
{
    public override async Task<ModulePermissions> GetModulePermissions(
        ModuleParams request,
        ServerCallContext context)
    {
        var result = await permissionService.GetModulePermissionsAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<ModulePermissions> GetUserPermissions(
        UserIdentity request,
        ServerCallContext context)
    {
        var result = await permissionService.GetUserPermissionsAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UpsertRolePermissionsResult> UpsertRolePermissions(
        RolePermissionUpsert request,
        ServerCallContext context)
    {
        var result = await permissionService.UpsertRolePermissionsAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}
