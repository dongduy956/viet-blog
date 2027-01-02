using Contracts.Protos.Jobs;
using Contracts.Results;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Application.Services;
using Google.Protobuf;
using Grpc.Core;

namespace Jobs.Grpc.Services;

public sealed class JobGrpcServiceImpl(IJobService jobs, TransferSummaryService transferSummary) : JobGrpcService.JobGrpcServiceBase
{
    public const string ExportPolicy = "ExportJob";

    public override Task ExportRoles(
        RoleExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateRoleExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportUsers(
        UserExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateUserExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportPosts(
        PostExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreatePostExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportComments(
        CommentExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateCommentExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportCategories(
        CategoryExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateCategoryExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportSeries(
        SeriesExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateSeriesExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportTags(
        TagExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateTagExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportShortLinks(
        ShortLinkExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateShortLinkExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportNewsletterSubscriptions(
        NewsletterSubscriptionExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateNewsletterSubscriptionExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportTelegramSubscriptions(
        TelegramSubscriptionExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateTelegramSubscriptionExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override Task ExportBroadcasts(
        BroadcastExportParams request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context) =>
        ExportAsync(
            () => jobs.CreateBroadcastExportAsync(
                request,
                context.CancellationToken),
            responseStream,
            context);

    public override async Task<JobRecord> CreateRoleExport(
        RoleExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateRoleExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateUserExport(
        UserExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateUserExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreatePostExport(
        PostExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreatePostExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateCommentExport(
        CommentExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateCommentExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateCategoryExport(
        CategoryExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateCategoryExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateSeriesExport(
        SeriesExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateSeriesExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateTagExport(
        TagExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateTagExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateShortLinkExport(
        ShortLinkExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateShortLinkExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateNewsletterSubscriptionExport(
        NewsletterSubscriptionExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateNewsletterSubscriptionExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateTelegramSubscriptionExport(
        TelegramSubscriptionExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateTelegramSubscriptionExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateBroadcastExport(
        BroadcastExportParams request,
        ServerCallContext context)
    {
        var result = await jobs.CreateBroadcastExportAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> CreateBroadcast(
        BroadcastCreation request,
        ServerCallContext context)
    {
        var result = await jobs.CreateBroadcastAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BroadcastPreviewResult> PreviewBroadcast(
        BroadcastPreviewRequest request,
        ServerCallContext context)
    {
        var result = await jobs.PreviewBroadcastAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BroadcastCatalog> ListBroadcasts(
        BroadcastListParams request,
        ServerCallContext context)
    {
        var result = await jobs.ListBroadcastsAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BroadcastDetail> GetBroadcast(
        JobLookup request,
        ServerCallContext context)
    {
        var result = await jobs.GetBroadcastAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BroadcastCancellationResult> CancelBroadcast(
        JobLookup request, ServerCallContext context) =>
        (await jobs.CancelBroadcastAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<BroadcastDeletionResult> DeleteBroadcast(
        JobLookup request,
        ServerCallContext context)
    {
        var result = await jobs.DeleteBroadcastAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<BroadcastBatchDeletionResult> DeleteBroadcasts(
        BroadcastBatchDeletion request,
        ServerCallContext context)
    {
        var result = await jobs.DeleteBroadcastsAsync(
            request,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<JobRecord> GetJob(
        JobLookup request,
        ServerCallContext context)
    {
        var result = await jobs.GetAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TransferJobCatalog> ListTransferJobs(
        TransferJobQuery request,
        ServerCallContext context)
    {
        var result = await jobs.ListTransfersAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<TransferSummary> GetTransferSummary(
        TransferSummaryQuery request,
        ServerCallContext context) =>
        (await transferSummary.GetAsync(request, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task DownloadJob(
        JobLookup request,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context)
    {
        var result = await jobs.DownloadAsync(request, context.CancellationToken);
        if (!result.IsSuccess)
        {
            await WriteFailureAsync(result.Errors, responseStream, context.CancellationToken);
            return;
        }

        await WriteDownloadAsync(result.Value!, responseStream, context.CancellationToken);
    }

    private async Task ExportAsync(
        Func<Task<ServiceResult<JobRecord>>> create,
        IServerStreamWriter<ExportFileChunk> responseStream,
        ServerCallContext context)
    {
        var createResult = await create();
        if (!createResult.IsSuccess)
        {
            await WriteFailureAsync(createResult.Errors, responseStream, context.CancellationToken);
            return;
        }

        var job = createResult.Value!;
        await context.WriteResponseHeadersAsync(new Metadata { { "x-export-job-id", job.Id } });
        var downloadResult = await jobs.WaitForDownloadAsync(
            new JobLookup { Id = job.Id },
            context.CancellationToken);
        if (!downloadResult.IsSuccess)
        {
            await WriteFailureAsync(downloadResult.Errors, responseStream, context.CancellationToken);
            return;
        }

        await WriteDownloadAsync(downloadResult.Value!, responseStream, context.CancellationToken);
    }

    private static async Task WriteFailureAsync(
        IEnumerable<ServiceError> errors,
        IServerStreamWriter<ExportFileChunk> responseStream,
        CancellationToken cancellationToken)
    {
        var response = ServiceResult<ExportFileChunk>
            .Failure(errors)
            .ToGrpcResponse(chunk => chunk);
        await responseStream.WriteAsync(response, cancellationToken);
    }

    private static async Task WriteDownloadAsync(
        ExportDownload download,
        IServerStreamWriter<ExportFileChunk> responseStream,
        CancellationToken cancellationToken)
    {
        await using var file = download.Content;
        await responseStream.WriteAsync(new ExportFileChunk
        {
            JobId = download.JobId.ToString(),
            FileName = download.FileName,
            FileSize = download.FileSize,
            ContentType = download.ContentType
        }, cancellationToken);

        var buffer = new byte[65536];
        int bytesRead;
        while ((bytesRead = await file.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await responseStream.WriteAsync(new ExportFileChunk
            {
                Data = ByteString.CopyFrom(buffer, 0, bytesRead)
            }, cancellationToken);
        }
    }
}

