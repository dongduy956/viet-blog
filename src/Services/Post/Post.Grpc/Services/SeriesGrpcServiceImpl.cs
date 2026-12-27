using Contracts.Common;
using Contracts.Protos.Post;
using Contracts.Results;
using Post.Application.Interfaces;
using Grpc.Core;

namespace Post.Grpc.Services;

public class SeriesGrpcServiceImpl(
    ISeriesService seriesService,
    ICurrentUser currentUser) : SeriesGrpcService.SeriesGrpcServiceBase
{
    public override async Task<SeriesDetail> GetSeries(
        SeriesLookup request,
        ServerCallContext context)
    {
        var result = await seriesService.GetByIdAsync(request, context.CancellationToken);
        if (result.IsSuccess && !result.Value!.Series.IsActive && !currentUser.HasPermission("series:1"))
            result = ServiceResult<SeriesDetail>.Failure(
                ServiceError.NotFound("Series not found", "series_not_found"));

        return result.ToGrpcResponse(response => response);
    }

    public override async Task<SeriesDetail> CreateSeries(
        SeriesCreation request,
        ServerCallContext context)
    {
        var result = await seriesService.CreateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<SeriesDetail> UpdateSeries(
        SeriesUpdate request,
        ServerCallContext context)
    {
        var result = await seriesService.UpdateAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteSeriesResult> DeleteSeries(
        SeriesLookup request,
        ServerCallContext context)
    {
        var result = await seriesService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BatchDeletionResult> DeleteSeriesBatch(
        BatchDeletion request,
        ServerCallContext context)
    {
        var result = await seriesService.DeleteManyAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<SeriesCatalog> GetSeriesCatalog(
        SeriesParams request,
        ServerCallContext context)
    {
        var serviceRequest = request;
        if (!currentUser.HasPermission("series:1"))
        {
            serviceRequest = request.Clone();
            serviceRequest.IsActive = true;
        }

        var result = await seriesService.ListAsync(serviceRequest, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}
