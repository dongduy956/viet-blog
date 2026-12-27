using System.Security.Cryptography;
using System.Text;
using Auth.Application.Interfaces;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Contracts.Results;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Auth.Grpc.Services;

public sealed class UserExportGrpcServiceImpl(
    IUserService userService,
    IOptions<ExportSourceOptions> options) : UserExportGrpcService.UserExportGrpcServiceBase
{
    public override async Task StreamUsers(
        UserParams request,
        IServerStreamWriter<UserProfileMessage> responseStream,
        ServerCallContext context)
    {
        var expectedKey = options.Value.ServiceKey;
        var suppliedKey = context.RequestHeaders.GetValue(ExportSourceOptions.KeyHeader) ?? "";
        if (expectedKey.Length < 32 || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedKey), Encoding.UTF8.GetBytes(suppliedKey)))
        {
            await responseStream.WriteAsync(
                ServiceResult<UserProfileMessage>
                    .Failure(ServiceError.Unauthorized("Export service authentication required"))
                    .ToGrpcResponse(response => response),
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
            var result = await userService.ListAsync(filters, context.CancellationToken);
            if (!result.IsSuccess)
            {
                await responseStream.WriteAsync(
                    ServiceResult<UserProfileMessage>
                        .Failure(result.Errors)
                        .ToGrpcResponse(response => response),
                    context.CancellationToken);
                return;
            }

            var page = result.Value!;
            foreach (var user in page.Users)
                await responseStream.WriteAsync(user, context.CancellationToken);

            if (string.IsNullOrEmpty(page.After)) break;
            if (page.After == filters.After)
            {
                await responseStream.WriteAsync(
                    ServiceResult<UserProfileMessage>
                        .Failure(ServiceError.Internal("Export cursor did not advance", "export_cursor_stalled"))
                        .ToGrpcResponse(response => response),
                    context.CancellationToken);
                return;
            }
            filters.After = page.After;
        }
    }
}
