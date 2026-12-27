using Contracts.Configurations;
using Contracts.Protos.Post;
using Contracts.Results;
using Post.Application.Interfaces;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Post.Grpc.Services;

public sealed class CategoryExportGrpcServiceImpl(
    ICategoryService categoryService,
    IOptions<ExportSourceOptions> options) : CategoryExportGrpcService.CategoryExportGrpcServiceBase
{
    public override async Task StreamCategories(
        CategoryParams request,
        IServerStreamWriter<CategoryProfileMessage> responseStream,
        ServerCallContext context)
    {
        if (!await ExportServiceAuthentication.TryAuthenticateAsync(context, options, responseStream)) return;
        var filters = request.Clone();
        filters.Before = string.Empty;
        filters.After = string.Empty;
        filters.Limit = 200;

        while (true)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var pageResult = await categoryService.ListAsync(filters, context.CancellationToken);
            if (!pageResult.IsSuccess)
            {
                await responseStream.WriteAsync(
                    ServiceResult.Failure(pageResult.Errors).ToGrpcResponse(() => new CategoryProfileMessage()),
                    context.CancellationToken);
                return;
            }

            var page = pageResult.Value!;
            foreach (var category in page.Categories)
                await responseStream.WriteAsync(category, context.CancellationToken);

            if (string.IsNullOrEmpty(page.After)) break;
            if (page.After == filters.After)
            {
                var failure = ServiceResult.Failure(
                    ServiceError.Internal("Export cursor did not advance", "export_cursor_stalled"));
                await responseStream.WriteAsync(
                    failure.ToGrpcResponse(() => new CategoryProfileMessage()),
                    context.CancellationToken);
                return;
            }
            filters.After = page.After;
        }
    }
}
