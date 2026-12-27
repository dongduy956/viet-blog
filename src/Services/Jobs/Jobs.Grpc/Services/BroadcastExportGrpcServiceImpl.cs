using System.Security.Cryptography;
using System.Text;
using Contracts.Configurations;
using Contracts.Protos.Jobs;
using Contracts.Results;
using Jobs.Application.Interfaces;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Jobs.Grpc.Services;

public sealed class BroadcastExportGrpcServiceImpl(
    IJobService jobs,
    IOptions<ExportSourceOptions> options)
    : BroadcastExportGrpcService.BroadcastExportGrpcServiceBase
{
    public override async Task StreamBroadcasts(
        BroadcastListParams request,
        IServerStreamWriter<BroadcastRecord> responseStream,
        ServerCallContext context)
    {
        if (!await TryAuthenticateAsync(context, responseStream)) return;

        var filters = request.Clone();
        filters.Before = string.Empty;
        filters.After = string.Empty;
        filters.Limit = 100;

        while (true)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var pageResult = await jobs.ListBroadcastsForExportAsync(
                filters,
                context.CancellationToken);
            if (!pageResult.IsSuccess)
            {
                await responseStream.WriteAsync(
                    ServiceResult.Failure(pageResult.Errors)
                        .ToGrpcResponse(() => new BroadcastRecord()),
                    context.CancellationToken);
                return;
            }

            var page = pageResult.Value!;
            foreach (var broadcast in page.Broadcasts)
                await responseStream.WriteAsync(broadcast, context.CancellationToken);

            if (string.IsNullOrEmpty(page.After)) return;
            if (page.After == filters.After)
            {
                var failure = ServiceResult.Failure(
                    ServiceError.Internal(
                        "Export cursor did not advance",
                        "export_cursor_stalled"));
                await responseStream.WriteAsync(
                    failure.ToGrpcResponse(() => new BroadcastRecord()),
                    context.CancellationToken);
                return;
            }

            filters.After = page.After;
        }
    }

    private async Task<bool> TryAuthenticateAsync(
        ServerCallContext context,
        IServerStreamWriter<BroadcastRecord> responseStream)
    {
        var expectedKey = options.Value.ServiceKey;
        var suppliedKey = context.RequestHeaders.GetValue(ExportSourceOptions.KeyHeader) ?? string.Empty;
        var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
        var suppliedBytes = Encoding.UTF8.GetBytes(suppliedKey);
        if (expectedKey.Length >= 32 &&
            suppliedBytes.Length == expectedBytes.Length &&
            CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
        {
            return true;
        }

        var failure = ServiceResult.Failure(
            ServiceError.Unauthorized(
                "Export service authentication required",
                "export_auth_required"));
        await responseStream.WriteAsync(
            failure.ToGrpcResponse(() => new BroadcastRecord()),
            context.CancellationToken);
        return false;
    }
}
