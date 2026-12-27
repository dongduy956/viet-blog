using Auth.Application.Interfaces;
using Contracts.Protos.Auth;
using Contracts.Results;
using Grpc.Core;

namespace Auth.Grpc.Services;

public class RoleGrpcServiceImpl(IRoleService roleService) : RoleGrpcService.RoleGrpcServiceBase
{
    public override async Task<RoleDetail> GetRole(RoleLookup request, ServerCallContext context)
    {
        var result = await roleService.GetByIdAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<RoleDetail> CreateRole(RoleCreation request, ServerCallContext context)
    {
        var result = await roleService.CreateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<RoleDetail> UpdateRole(RoleUpdate request, ServerCallContext context)
    {
        var result = await roleService.UpdateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteRoleResult> DeleteRole(RoleLookup request, ServerCallContext context)
    {
        var result = await roleService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BatchDeletionResult> DeleteRoles(BatchDeletion request, ServerCallContext context)
    {
        var result = await roleService.DeleteManyAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<RoleCatalog> GetRoles(RoleParams request, ServerCallContext context)
    {
        var result = await roleService.ListAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}

