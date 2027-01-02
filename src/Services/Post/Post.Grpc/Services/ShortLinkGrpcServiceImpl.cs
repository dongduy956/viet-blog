using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Grpc.Core;
using Post.Application.Interfaces;

namespace Post.Grpc.Services;

public sealed class ShortLinkGrpcServiceImpl(
    IShortLinkService links,
    IShortLinkVisitService visits,
    ICurrentUser currentUser) : ShortLinkGrpcService.ShortLinkGrpcServiceBase
{
    public override async Task<ShortLinkOutcome> OpenShortLink(ShortLinkVisit request, ServerCallContext context) =>
        (await visits.OpenAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<ShortLinkOutcome> UnlockShortLink(ShortLinkUnlock request, ServerCallContext context) =>
        (await visits.UnlockAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<SharedLink> ShareContent(ShareTarget request, ServerCallContext context) =>
        (await visits.ShareAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<ShortLinkDetail> GetShortLink(ShortLinkLookup request, ServerCallContext context) =>
        (await links.GetAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<ShortLinkCatalog> ListShortLinks(ShortLinkParams request, ServerCallContext context) =>
        (await links.ListAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<ShortLinkStats> GetShortLinkStats(ShortLinkStatsQuery request, ServerCallContext context) =>
        (await links.GetStatsAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<ShortLinkDetail> CreateShortLink(ShortLinkCreation request, ServerCallContext context) =>
        (await links.CreateAsync(request, currentUser.UserId, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<ShortLinkDetail> UpdateShortLink(ShortLinkUpdate request, ServerCallContext context) =>
        (await links.UpdateAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<DeleteShortLinkResult> DeleteShortLink(ShortLinkLookup request, ServerCallContext context) =>
        (await links.DeleteAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<BatchDeletionResult> DeleteShortLinks(BatchDeletion request, ServerCallContext context) =>
        (await links.DeleteManyAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);
}
