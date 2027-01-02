using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Auth.Grpc.Services;

/// <summary>Follower IDs for other services, which use them to announce a new post.</summary>
public sealed class FollowerExportGrpcServiceImpl(
    IAuthUnitOfWork uow,
    IOptions<ExportSourceOptions> options) : FollowerExportGrpcService.FollowerExportGrpcServiceBase
{
    private const int BatchSize = 500;

    public override async Task StreamFollowerIds(
        FollowerExportQuery request,
        IServerStreamWriter<FollowerIdBatch> responseStream,
        ServerCallContext context)
    {
        if (!ImportBatchProtocol.IsServiceAuthorized(context.RequestHeaders, options.Value.ServiceKey))
            throw new RpcException(new Status(StatusCode.Unauthenticated, "Service authentication required"));

        var last = 0L;
        while (true)
        {
            var ids = await uow.UserFollows.Query().AsNoTracking()
                .Where(follow => follow.FollowingId == request.UserId && follow.FollowerId > last &&
                    follow.Follower.IsActive && follow.Follower.DeletedAt == null)
                .OrderBy(follow => follow.FollowerId).Select(follow => follow.FollowerId)
                .Take(BatchSize).ToListAsync(context.CancellationToken);
            if (ids.Count == 0) return;
            var batch = new FollowerIdBatch();
            batch.UserIds.AddRange(ids);
            await responseStream.WriteAsync(batch, context.CancellationToken);
            last = ids[^1];
        }
    }
}
