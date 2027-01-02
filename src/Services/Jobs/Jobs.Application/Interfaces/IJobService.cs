using System.Text.Json;
using Contracts.Protos.Jobs;
using Contracts.Results;
using Jobs.Domain.Entities;

namespace Jobs.Application.Interfaces;

public interface IJobService
{
    Task<ServiceResult<JobRecord>> CreateRoleExportAsync(
        RoleExportParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateUserExportAsync(
        UserExportParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreatePostExportAsync(
        PostExportParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateCommentExportAsync(
        CommentExportParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateCategoryExportAsync(
        CategoryExportParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateSeriesExportAsync(
        SeriesExportParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateTagExportAsync(
        TagExportParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateShortLinkExportAsync(
        ShortLinkExportParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateNewsletterSubscriptionExportAsync(
        NewsletterSubscriptionExportParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateTelegramSubscriptionExportAsync(
        TelegramSubscriptionExportParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateBroadcastExportAsync(
        BroadcastExportParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> CreateBroadcastAsync(
        BroadcastCreation request, CancellationToken cancellationToken = default);
    Task<ServiceResult<BroadcastPreviewResult>> PreviewBroadcastAsync(
        BroadcastPreviewRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<BroadcastCatalog>> ListBroadcastsAsync(
        BroadcastListParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<BroadcastCatalog>> ListBroadcastsForExportAsync(
        BroadcastListParams request, CancellationToken cancellationToken = default);
    Task<ServiceResult<BroadcastDetail>> GetBroadcastAsync(
        JobLookup request, CancellationToken cancellationToken = default);
    Task<ServiceResult<BroadcastCancellationResult>> CancelBroadcastAsync(
        JobLookup request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<BroadcastDeletionResult>> DeleteBroadcastAsync(
        JobLookup request, CancellationToken cancellationToken = default);
    Task<ServiceResult<BroadcastBatchDeletionResult>> DeleteBroadcastsAsync(
        BroadcastBatchDeletion request, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyDictionary<long, BroadcastJobNotification>>> GetBroadcastNotificationsAsync(
        IReadOnlyCollection<long> ids, CancellationToken cancellationToken = default);
    Task<ServiceResult<JobRecord>> GetAsync(JobLookup request, CancellationToken cancellationToken = default);
    Task<ServiceResult<TransferJobCatalog>> ListTransfersAsync(
        TransferJobQuery request, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyDictionary<long, ExportJob>>> GetOwnedAsync(
        IReadOnlyCollection<long> ids, CancellationToken cancellationToken = default);
    Task<ServiceResult<ExportDownload>> WaitForDownloadAsync(
        JobLookup request, CancellationToken cancellationToken = default);
    Task<ServiceResult<ExportDownload>> DownloadAsync(
        JobLookup request,
        CancellationToken cancellationToken = default);
    Task<int> CleanupAsync(CancellationToken cancellationToken = default);
}
public sealed record CreateExportJob(
    string Definition,
    string ResourceType,
    string Format,
    string Source,
    string SourceUrl,
    string ServiceName,
    string MethodName,
    IReadOnlyList<string> Headers,
    string RequestJson);

public sealed record ExportJob
{
    public long Id { get; set; }
    public JobType JobType { get; set; }
    public required string ResourceType { get; set; }
    public required string Format { get; set; }
    public JobStatus Status { get; set; }
    public long Progress { get; set; }
    public int Attempts { get; set; }
    public string? FileName { get; set; }
    public long? FileSize { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public static ExportJob ToModel(JobEntity entity)
    {
        var request = ExportJobSerializer.Parse(entity);
        return new ExportJob
        {
            Id = entity.Id,
            JobType = entity.JobType,
            ResourceType = request.ResourceType,
            Format = request.Format,
            Status = entity.Status,
            Progress = entity.Progress,
            Attempts = entity.Attempts,
            FileName = entity.FileName,
            FileSize = entity.FileSize,
            Error = entity.Error,
            CreatedAt = entity.CreatedAt,
            StartedAt = entity.StartedAt,
            CompletedAt = entity.CompletedAt
        };
    }
}

public sealed record ExportDownload(
    long JobId,
    Stream Content,
    string FileName,
    long FileSize,
    string ContentType);

public static class ExportJobSerializer
{
    public static CreateExportJob Parse(JobEntity job) =>
        job.JobType == JobType.Export
            ? JsonSerializer.Deserialize<CreateExportJob>(job.RequestJson)
                ?? throw new InvalidOperationException("Missing export job request.")
            : throw new InvalidOperationException("Job is not an export job.");
}
