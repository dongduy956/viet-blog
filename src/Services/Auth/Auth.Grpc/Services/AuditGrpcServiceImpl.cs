using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Auth.Grpc.Services;

/// <summary>Takes the audit entries of the other services.</summary>
public sealed class AuditGrpcServiceImpl(
    IAuditSink sink,
    IOptions<ExportSourceOptions> options) : AuditGrpcService.AuditGrpcServiceBase
{
    public override async Task<AuditReceipt> RecordAuditEntries(AuditEntryBatch request, ServerCallContext context)
    {
        if (!ImportBatchProtocol.IsServiceAuthorized(context.RequestHeaders, options.Value.ServiceKey))
            throw new RpcException(new Status(StatusCode.Unauthenticated, "Service authentication required"));
        await sink.WriteAsync(request, context.CancellationToken);
        return new AuditReceipt { Recorded = request.Entries.Count };
    }
}
