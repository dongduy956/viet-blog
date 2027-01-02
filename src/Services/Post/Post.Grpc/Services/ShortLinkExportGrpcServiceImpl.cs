using Contracts.Configurations;
using Contracts.Protos.Post;
using Contracts.Results;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Post.Application.Interfaces;
using Post.Application.ShortLinks;

namespace Post.Grpc.Services;

public sealed class ShortLinkExportGrpcServiceImpl(
    IShortLinkService links,
    IOptions<ExportSourceOptions> options,
    IOptions<ShortLinkOptions> shortLinks) : ShortLinkExportGrpcService.ShortLinkExportGrpcServiceBase
{
    public override async Task StreamShortLinks(
        ShortLinkParams request,
        IServerStreamWriter<ShortLinkRecord> responseStream,
        ServerCallContext context)
    {
        if (!await ExportServiceAuthentication.TryAuthenticateAsync(context, options, responseStream)) return;
        var filters = request.Clone();
        filters.Before = string.Empty;
        filters.After = string.Empty;
        filters.Limit = 100;
        // Visits keep changing the other order, which would repeat or skip links between pages.
        filters.Sort = "newest";
        var site = shortLinks.Value.PublicUrl.TrimEnd('/');

        do
        {
            var page = await links.ListAsync(filters, context.CancellationToken);
            if (!page.IsSuccess)
            {
                await responseStream.WriteAsync(
                    ServiceResult.Failure(page.Errors).ToGrpcResponse(() => new ShortLinkRecord()),
                    context.CancellationToken);
                return;
            }

            foreach (var link in page.Value!.Links)
            {
                // A path is enough inside the site, but the file is opened elsewhere.
                if (link.TargetUrl.StartsWith('/')) link.TargetUrl = site + link.TargetUrl;
                await responseStream.WriteAsync(link, context.CancellationToken);
            }
            filters.After = page.Value.After;
        } while (filters.After.Length > 0);
    }
}
