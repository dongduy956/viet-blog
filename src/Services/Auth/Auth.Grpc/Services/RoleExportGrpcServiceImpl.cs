using System.Security.Cryptography;
using System.Text;
using Auth.Application.Interfaces;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Contracts.Results;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Auth.Grpc.Services;

public sealed class RoleExportGrpcServiceImpl(
    IRoleService roleService,
    IOptions<ExportSourceOptions> options) : RoleExportGrpcService.RoleExportGrpcServiceBase
{
    public override async Task StreamRoles(
        RoleParams request,
        IServerStreamWriter<RoleProfileMessage> responseStream,
        ServerCallContext context)
    {
        var expectedKey = options.Value.ServiceKey;
        var suppliedKey = context.RequestHeaders.GetValue(ExportSourceOptions.KeyHeader) ?? "";
        if (expectedKey.Length < 32 || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedKey), Encoding.UTF8.GetBytes(suppliedKey)))
        {
            var failure = ServiceResult.Failure(
                ServiceError.Unauthorized("Export service authentication required", "export_auth_required"));
            await responseStream.WriteAsync(
                failure.ToGrpcResponse(() => new RoleProfileMessage()),
                context.CancellationToken);
            return;
        }

        var filters = request.Clone();
        filters.Before = string.Empty;
        filters.After = string.Empty;
        filters.Limit = 200;

        while (true)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var pageResult = await roleService.ListAsync(filters, context.CancellationToken);
            if (!pageResult.IsSuccess)
            {
                await responseStream.WriteAsync(
                    ServiceResult.Failure(pageResult.Errors).ToGrpcResponse(() => new RoleProfileMessage()),
                    context.CancellationToken);
                return;
            }

            var page = pageResult.Value!;
            foreach (var role in page.Roles)
                await responseStream.WriteAsync(role, context.CancellationToken);

            if (string.IsNullOrEmpty(page.After))
                break;
            if (page.After == filters.After)
            {
                var failure = ServiceResult.Failure(
                    ServiceError.Internal("Export cursor did not advance", "export_cursor_stalled"));
                await responseStream.WriteAsync(
                    failure.ToGrpcResponse(() => new RoleProfileMessage()),
                    context.CancellationToken);
                return;
            }
            filters.After = page.After;
        }
    }
}
