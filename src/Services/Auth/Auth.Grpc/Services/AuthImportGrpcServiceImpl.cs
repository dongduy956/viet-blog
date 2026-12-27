using Auth.Application.Interfaces;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Imports;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Auth.Grpc.Services;

public sealed class AuthImportGrpcServiceImpl(
    IRoleService roles,
    IUserService users,
    IOptions<ExportSourceOptions> options) : AuthImportGrpcService.AuthImportGrpcServiceBase
{
    public override Task<ImportBatchResult> ImportRoles(
        RoleImportBatch request,
        ServerCallContext context) =>
        IsAuthorized(context)
            ? roles.ImportAsync(request, context.CancellationToken)
            : Task.FromResult(ImportBatchProtocol.Unauthorized(request.Context));

    public override Task<ImportBatchResult> ImportUsers(
        UserImportBatch request,
        ServerCallContext context) =>
        IsAuthorized(context)
            ? users.ImportAsync(request, context.CancellationToken)
            : Task.FromResult(ImportBatchProtocol.Unauthorized(request.Context));

    public override Task<UserReferenceResult> ResolveUsers(
        UserReferenceQuery request,
        ServerCallContext context) =>
        IsAuthorized(context)
            ? users.ResolveImportReferencesAsync(request, context.CancellationToken)
            : Task.FromResult(UnauthorizedReferences());

    private bool IsAuthorized(ServerCallContext context) =>
        ImportBatchProtocol.IsServiceAuthorized(context.RequestHeaders, options.Value.ServiceKey);

    private static UserReferenceResult UnauthorizedReferences() => new()
    {
        Result = ImportBatchProtocol.Unauthorized(null).Result
    };
}
