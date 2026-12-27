using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Imports;
using Post.Application.Interfaces;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Post.Grpc.Services;

public sealed class PostImportGrpcServiceImpl(
    ICategoryService categories,
    ISeriesService series,
    ITagService tags,
    IPostService posts,
    IOptions<ExportSourceOptions> options) : PostImportGrpcService.PostImportGrpcServiceBase
{
    public override Task<ImportBatchResult> ImportCategories(
        CategoryImportBatch request,
        ServerCallContext context) =>
        IsAuthorized(context)
            ? categories.ImportAsync(request, context.CancellationToken)
            : Task.FromResult(ImportBatchProtocol.Unauthorized(request.Context));

    public override Task<ImportBatchResult> ImportSeries(
        SeriesImportBatch request,
        ServerCallContext context) =>
        IsAuthorized(context)
            ? series.ImportAsync(request, context.CancellationToken)
            : Task.FromResult(ImportBatchProtocol.Unauthorized(request.Context));

    public override Task<ImportBatchResult> ImportTags(
        TagImportBatch request,
        ServerCallContext context) =>
        IsAuthorized(context)
            ? tags.ImportAsync(request, context.CancellationToken)
            : Task.FromResult(ImportBatchProtocol.Unauthorized(request.Context));

    public override Task<ImportBatchResult> ImportPosts(
        PostImportBatch request,
        ServerCallContext context) =>
        IsAuthorized(context)
            ? posts.ImportAsync(request, context.CancellationToken)
            : Task.FromResult(ImportBatchProtocol.Unauthorized(request.Context));

    private bool IsAuthorized(ServerCallContext context) =>
        ImportBatchProtocol.IsServiceAuthorized(context.RequestHeaders, options.Value.ServiceKey);
}
