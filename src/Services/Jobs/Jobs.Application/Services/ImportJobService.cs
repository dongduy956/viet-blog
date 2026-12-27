using System.Globalization;
using System.Text.Json;
using Contracts.Common;
using Contracts.Results;
using Jobs.Application.Exports;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;

namespace Jobs.Application.Services;

public sealed class ImportJobService(
    IJobsUnitOfWork uow,
    IImportFileStore files,
    IImportDefinitionRegistry definitions,
    ICurrentUser currentUser) : IImportJobService
{
    public async Task<ServiceResult<ImportJobModel>> CreateAsync(
        ImportJobCreation request,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUser(out var userId, out var authenticationError))
            return ServiceResult<ImportJobModel>.Failure(authenticationError!);

        if (!long.TryParse(
                request.UploadId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var uploadId) || uploadId <= 0)
            return ServiceResult<ImportJobModel>.Failure(
                ServiceError.Validation(
                    "Import upload ID is invalid.",
                    "uploadId",
                    "invalid_import_upload_id"));

        var upload = await uow.ImportUploads.FindOwnedAsync(uploadId, userId, cancellationToken);
        if (upload == null)
            return ServiceResult<ImportJobModel>.Failure(
                ServiceError.NotFound("Import upload was not found.", "import_upload_not_found"));
        if (upload.Status != ImportUploadStatus.Sealed || string.IsNullOrWhiteSpace(upload.FileKey) ||
            string.IsNullOrWhiteSpace(upload.Sha256) || !files.Exists(upload.FileKey))
            return ServiceResult<ImportJobModel>.Failure(
                ServiceError.FailedPrecondition("Import upload is not sealed.", "import_upload_not_sealed"));
        if (!currentUser.HasPermission($"{upload.ResourceType}:6"))
            return ServiceResult<ImportJobModel>.Failure(ServiceError.Forbidden());
        if (upload.JobId.HasValue)
            return await ExistingJobResultAsync(upload.JobId.Value, upload.Id, userId, cancellationToken);

        var definition = definitions.Get(upload.ResourceType);
        var envelope = new CreateImportJob(
            upload.Id,
            upload.ResourceType,
            upload.Format,
            ImportMode.Continue,
            definition.Version,
            upload.FileKey,
            upload.OriginalFileName,
            upload.UploadedSize,
            upload.Sha256);
        var job = new JobEntity
        {
            JobType = JobType.Import,
            RequestedBy = userId,
            RequestJson = JsonSerializer.Serialize(envelope)
        };

        await uow.BeginTransactionAsync(cancellationToken);
        try
        {
            await uow.Jobs.AddAsync(job, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            if (!await uow.ImportUploads.TryAttachJobAsync(
                    upload.Id,
                    userId,
                    job.Id,
                    DateTime.UtcNow,
                    cancellationToken))
            {
                await uow.RollbackTransactionAsync(cancellationToken);
                var attachedJobId = await uow.ImportUploads.FindAttachedJobIdAsync(
                    upload.Id,
                    userId,
                    cancellationToken);
                return attachedJobId.HasValue
                    ? await ExistingJobResultAsync(
                        attachedJobId.Value,
                        upload.Id,
                        userId,
                        cancellationToken)
                    : ServiceResult<ImportJobModel>.Failure(
                        ServiceError.Conflict(
                            "Import upload could not be attached to a job.",
                            "import_upload_attach_conflict"));
            }
            await uow.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await uow.RollbackTransactionAsync(cancellationToken);
            throw;
        }

        return ServiceResult<ImportJobModel>.Success(ToModel(job, envelope));
    }

    private async Task<ServiceResult<ImportJobModel>> ExistingJobResultAsync(
        long jobId,
        long uploadId,
        long userId,
        CancellationToken cancellationToken)
    {
        var job = await uow.Jobs.FindOwnedAsync(jobId, userId, cancellationToken);
        if (job == null || job.JobType != JobType.Import)
            return ServiceResult<ImportJobModel>.Failure(
                ServiceError.Conflict(
                    "Import upload references an unavailable job.",
                    "import_upload_job_missing"));

        try
        {
            var request = ImportJobSerializer.Parse(job);
            return request.UploadId == uploadId
                ? ServiceResult<ImportJobModel>.Success(ToModel(job, request))
                : ServiceResult<ImportJobModel>.Failure(
                    ServiceError.Conflict(
                        "Import upload references a different job.",
                        "import_upload_job_mismatch"));
        }
        catch (InvalidOperationException)
        {
            return ServiceResult<ImportJobModel>.Failure(
                ServiceError.Conflict(
                    "Import upload references an invalid job.",
                    "import_upload_job_invalid"));
        }
    }

    public async Task<ServiceResult<IReadOnlyDictionary<long, ImportJobModel>>> GetOwnedAsync(
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUser(out var userId, out var authenticationError))
            return ServiceResult<IReadOnlyDictionary<long, ImportJobModel>>.Failure(authenticationError!);
        if (ids.Count == 0)
            return ServiceResult<IReadOnlyDictionary<long, ImportJobModel>>.Success(
                new Dictionary<long, ImportJobModel>());

        var entities = await uow.Jobs.FindOwnedAsync(userId, ids, cancellationToken);
        var result = new Dictionary<long, ImportJobModel>();
        foreach (var (id, entity) in entities)
        {
            if (entity.JobType != JobType.Import) continue;
            try
            {
                var request = ImportJobSerializer.Parse(entity);
                if (CanAccess(request.ResourceType)) result[id] = ToModel(entity, request);
            }
            catch (InvalidOperationException) { }
        }
        return ServiceResult<IReadOnlyDictionary<long, ImportJobModel>>.Success(result);
    }

    public async Task<ServiceResult<ImportDownload>> DownloadErrorsAsync(
        long jobId,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUser(out var userId, out var authenticationError))
            return ServiceResult<ImportDownload>.Failure(authenticationError!);
        var job = await uow.Jobs.FindOwnedAsync(jobId, userId, cancellationToken);
        if (job == null || job.JobType != JobType.Import)
            return ServiceResult<ImportDownload>.Failure(
                ServiceError.NotFound("Import job was not found.", "import_job_not_found"));
        var request = ImportJobSerializer.Parse(job);
        if (!CanAccess(request.ResourceType))
            return ServiceResult<ImportDownload>.Failure(ServiceError.Forbidden());
        if (string.IsNullOrWhiteSpace(job.FileKey) || !files.Exists(job.FileKey))
            return ServiceResult<ImportDownload>.Failure(
                ServiceError.NotFound("Import error report is not available.", "import_error_report_not_found"));

        return ServiceResult<ImportDownload>.Success(new ImportDownload(
            files.OpenRead(job.FileKey),
            job.FileName ?? $"{request.ResourceType}-import-errors-{job.Id}.csv",
            job.FileSize ?? files.GetLength(job.FileKey),
            "text/csv"));
    }

    public async Task<ServiceResult<ImportDownload>> DownloadTemplateAsync(
        string resourceType,
        string format,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUser(out _, out var authenticationError))
            return ServiceResult<ImportDownload>.Failure(authenticationError!);
        resourceType = resourceType.Trim().ToLowerInvariant();
        format = string.IsNullOrWhiteSpace(format) ? "csv" : format.Trim().ToLowerInvariant();
        if (!definitions.TryGet(resourceType, 1, out var definition))
            return ServiceResult<ImportDownload>.Failure(
                ServiceError.Validation("Unsupported import resource.", "resourceType",
                    "unsupported_import_resource"));
        if (!CanAccess(resourceType))
            return ServiceResult<ImportDownload>.Failure(ServiceError.Forbidden());
        if (format is not ("csv" or "xlsx"))
            return ServiceResult<ImportDownload>.Failure(
                ServiceError.Validation("Only CSV and Excel (.xlsx) templates are supported.", "format",
                    "unsupported_import_format"));

        var output = new MemoryStream();
        if (format == "xlsx")
            await ExcelStreamWriter.WriteAsync(
                output,
                definition.Headers,
                TemplateRows(definition),
                _ => { },
                cancellationToken);
        else
            await CsvStreamWriter.WriteAsync(
                output,
                definition.Headers,
                TemplateRows(definition),
                _ => { },
                cancellationToken);
        output.Position = 0;
        return ServiceResult<ImportDownload>.Success(new ImportDownload(
            output,
            $"{resourceType}-import-template-v{definition.Version}.{format}",
            output.Length,
            format == "xlsx" ? ExcelStreamWriter.ContentType : "text/csv"));
    }

    private bool CanAccess(string resourceType) =>
        currentUser.HasPermission($"{resourceType}:1") ||
        currentUser.HasPermission($"{resourceType}:2") ||
        currentUser.HasPermission($"{resourceType}:4");

    private bool TryGetUser(out long userId, out ServiceError? error)
    {
        userId = currentUser.UserId;
        error = currentUser.IsAuthenticated && userId > 0
            ? null
            : ServiceError.Unauthorized("Authentication required.");
        return error == null;
    }

    private static ImportJobModel ToModel(JobEntity job, CreateImportJob request) => new(
        job.Id.ToString(),
        request.ResourceType,
        request.Format,
        job.Status.ToString(),
        job.Progress,
        job.Attempts,
        job.ResultJson ?? string.Empty,
        job.Error ?? string.Empty,
        job.FileName ?? string.Empty,
        job.FileSize ?? 0,
        job.CreatedAt,
        job.StartedAt,
        job.CompletedAt);

    private static async IAsyncEnumerable<IReadOnlyList<string?>> TemplateRows(ImportDefinition definition)
    {
        foreach (var row in definition.TemplateRows)
        {
            yield return row;
            await Task.Yield();
        }
    }
}
