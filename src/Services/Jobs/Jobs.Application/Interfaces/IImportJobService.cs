using Contracts.Results;

namespace Jobs.Application.Interfaces;

public interface IImportJobService
{
    Task<ServiceResult<ImportJobModel>> CreateAsync(
        ImportJobCreation request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyDictionary<long, ImportJobModel>>> GetOwnedAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ImportDownload>> DownloadErrorsAsync(
        long jobId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ImportDownload>> DownloadTemplateAsync(
        string resourceType,
        string format,
        CancellationToken cancellationToken = default);
}

public sealed record ImportJobCreation(string UploadId);

public sealed record ImportJobModel(
    string Id,
    string ResourceType,
    string Format,
    string Status,
    long Progress,
    int Attempts,
    string ResultJson,
    string Error,
    string ErrorFileName,
    long ErrorFileSize,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt);

public sealed record ImportDownload(
    Stream Content,
    string FileName,
    long FileSize,
    string ContentType);
