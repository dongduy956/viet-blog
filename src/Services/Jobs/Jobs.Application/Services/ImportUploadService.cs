using System.Collections.Concurrent;
using System.Security.Cryptography;
using Contracts.Common;
using Contracts.Results;
using Jobs.Application.Configurations;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Jobs.Application.Services;

public sealed class ImportUploadService(
    IJobsUnitOfWork uow,
    IImportFileStore files,
    IImportDefinitionRegistry definitions,
    ICurrentUser currentUser,
    IOptions<JobsOptions> options) : IImportUploadService
{
    private static readonly ConcurrentDictionary<long, byte> ActiveMutations = new();

    public async Task<ServiceResult<ImportUploadModel>> CreateAsync(
        ImportUploadCreation request,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUser(out var userId, out var authenticationError))
            return ServiceResult<ImportUploadModel>.Failure(authenticationError!);

        var resourceType = request.ResourceType.Trim().ToLowerInvariant();
        if (!definitions.TryGet(resourceType, 1, out _))
            return Invalid("Unsupported import resource.", "resourceType", "unsupported_import_resource");
        if (!currentUser.HasPermission($"{resourceType}:1") &&
            !currentUser.HasPermission($"{resourceType}:6"))
            return ServiceResult<ImportUploadModel>.Failure(ServiceError.Forbidden());
        if (request.FileSize <= 0 || request.FileSize > options.Value.ImportMaxUploadBytes)
            return Invalid("Import file size is invalid.", "fileSize", "invalid_import_file_size");

        var fileName = Path.GetFileName(request.FileName.Trim());
        if (fileName.Length is < 1 or > 250 || fileName != request.FileName.Trim())
            return Invalid("Import file name is invalid.", "fileName", "invalid_import_file_name");
        var format = Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".csv" => "csv",
            ".xlsx" => "xlsx",
            _ => string.Empty
        };
        if (format.Length == 0)
            return Invalid("Only CSV and Excel (.xlsx) imports are supported.", "fileName",
                "unsupported_import_format");

        var upload = new ImportUploadEntity
        {
            RequestedBy = userId,
            ResourceType = resourceType,
            Format = format,
            OriginalFileName = fileName,
            ContentType = NormalizeContentType(request.ContentType, format),
            PartialFileKey = $"{Guid.NewGuid():N}.upload.partial",
            DeclaredSize = request.FileSize,
            Status = ImportUploadStatus.Created
        };
        await uow.ImportUploads.AddAsync(upload, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<ImportUploadModel>.Success(ImportUploadModel.FromEntity(upload));
    }

    public async Task<ServiceResult<ImportUploadModel>> GetAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUser(out var userId, out var authenticationError))
            return ServiceResult<ImportUploadModel>.Failure(authenticationError!);
        var upload = await FindOwnedAndTouchAsync(id, userId, cancellationToken);
        if (upload == null)
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.NotFound("Import upload was not found.", "import_upload_not_found"));
        if (upload.Status != ImportUploadStatus.Sealed)
        {
            var finalFileKey = FinalFileKey(upload);
            var finalFileExists = files.Exists(finalFileKey);
            var persistedSize = finalFileExists
                ? files.GetLength(finalFileKey)
                : files.Exists(upload.PartialFileKey)
                    ? files.GetLength(upload.PartialFileKey)
                    : 0;
            if (persistedSize > upload.DeclaredSize)
                return ServiceResult<ImportUploadModel>.Failure(
                    ServiceError.Conflict(
                        "The persisted import upload exceeds its declared size.",
                        "import_upload_corrupted"));
            if (finalFileExists && persistedSize != upload.DeclaredSize)
                return ServiceResult<ImportUploadModel>.Failure(
                    ServiceError.Conflict(
                        "The finalized import upload has an invalid size.",
                        "import_upload_corrupted"));
            await UpdateProgressAsync(upload, persistedSize, cancellationToken);
        }
        return ServiceResult<ImportUploadModel>.Success(ImportUploadModel.FromEntity(upload));
    }

    public async Task<ServiceResult<ImportUploadModel>> UploadAsync(
        long id,
        long offset,
        Stream content,
        long? contentLength,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUser(out var userId, out var authenticationError))
            return ServiceResult<ImportUploadModel>.Failure(authenticationError!);
        var upload = await FindOwnedAndTouchAsync(id, userId, cancellationToken);
        if (upload == null)
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.NotFound("Import upload was not found.", "import_upload_not_found"));
        if (upload.Status == ImportUploadStatus.Sealed)
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.Conflict("A sealed import upload is immutable.", "import_upload_sealed"));
        if (!ActiveMutations.TryAdd(id, 0))
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.Conflict(
                    "Import upload is already being modified.",
                    "import_upload_busy"));

        try
        {
            return await UploadLockedAsync(upload, offset, content, contentLength, cancellationToken);
        }
        finally
        {
            ActiveMutations.TryRemove(id, out _);
        }
    }

    private async Task<ServiceResult<ImportUploadModel>> UploadLockedAsync(
        ImportUploadEntity upload,
        long offset,
        Stream content,
        long? contentLength,
        CancellationToken cancellationToken)
    {
        if (offset > upload.DeclaredSize)
            return Invalid("Upload offset exceeds the declared file size.", "Upload-Offset",
                "invalid_upload_offset");
        if (contentLength is <= 0)
            return Invalid("Import upload chunks cannot be empty.", "contentLength",
                "empty_import_chunk");
        if (contentLength > upload.DeclaredSize - offset)
            return Invalid("Import upload chunk exceeds the declared file size.", "contentLength",
                "import_size_mismatch");

        var finalFileKey = FinalFileKey(upload);
        if (files.Exists(finalFileKey))
        {
            var finalSize = files.GetLength(finalFileKey);
            if (finalSize != upload.DeclaredSize)
                return ServiceResult<ImportUploadModel>.Failure(
                    ServiceError.Conflict(
                        "The finalized import upload has an invalid size.",
                        "import_upload_corrupted"));
            await UpdateProgressAsync(upload, finalSize, cancellationToken);
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.Conflict(
                    "Import upload is already complete and ready to seal.",
                    "import_upload_already_complete"));
        }

        Stream output;
        try
        {
            output = files.OpenWrite(upload.PartialFileKey);
        }
        catch (IOException)
        {
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.Conflict(
                    "Import upload is already being modified.",
                    "import_upload_busy"));
        }
        await using var outputScope = output;
        var persistedSize = output.Length;
        if (persistedSize > upload.DeclaredSize)
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.Conflict(
                    "The persisted import upload exceeds its declared size.",
                    "import_upload_corrupted"));
        if (offset != persistedSize)
        {
            await UpdateProgressAsync(upload, persistedSize, cancellationToken);
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.Conflict(
                    $"Upload offset mismatch. Expected {persistedSize}.",
                    "import_upload_offset_mismatch",
                    "Upload-Offset"));
        }

        output.Position = offset;
        var buffer = new byte[65536];
        long written = 0;
        while (true)
        {
            var read = await content.ReadAsync(buffer, cancellationToken);
            if (read == 0) break;
            if (written + read > upload.DeclaredSize - offset)
            {
                output.SetLength(offset);
                return Invalid("Import upload exceeded its declared size.", "file",
                    "invalid_import_upload");
            }
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            written += read;
        }
        if (written == 0)
            return Invalid("Import upload chunks cannot be empty.", "file", "empty_import_chunk");

        await output.FlushAsync(cancellationToken);
        await UpdateProgressAsync(upload, offset + written, cancellationToken);
        return ServiceResult<ImportUploadModel>.Success(ImportUploadModel.FromEntity(upload));
    }

    public async Task<ServiceResult<ImportUploadModel>> SealAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUser(out var userId, out var authenticationError))
            return ServiceResult<ImportUploadModel>.Failure(authenticationError!);
        var upload = await FindOwnedAndTouchAsync(id, userId, cancellationToken);
        if (upload == null)
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.NotFound("Import upload was not found.", "import_upload_not_found"));
        if (upload.Status == ImportUploadStatus.Sealed)
            return ServiceResult<ImportUploadModel>.Success(ImportUploadModel.FromEntity(upload));
        if (!ActiveMutations.TryAdd(id, 0))
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.Conflict(
                    "Import upload is already being modified.",
                    "import_upload_busy"));

        try
        {
            return await SealLockedAsync(upload, cancellationToken);
        }
        finally
        {
            ActiveMutations.TryRemove(id, out _);
        }
    }

    private async Task<ServiceResult<ImportUploadModel>> SealLockedAsync(
        ImportUploadEntity upload,
        CancellationToken cancellationToken)
    {

        var fileKey = FinalFileKey(upload);
        var sourceKey = files.Exists(fileKey) ? fileKey : upload.PartialFileKey;
        if (!files.Exists(sourceKey))
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.NotFound("Uploaded import file is missing.", "import_upload_file_missing"));
        var persistedSize = files.GetLength(sourceKey);
        if (persistedSize != upload.DeclaredSize)
        {
            if (sourceKey == upload.PartialFileKey && persistedSize < upload.DeclaredSize)
                await UpdateProgressAsync(upload, persistedSize, cancellationToken);
            return ServiceResult<ImportUploadModel>.Failure(
                ServiceError.FailedPrecondition("Import upload is not complete.", "import_upload_not_ready"));
        }

        var sha256 = await ComputeSha256Async(sourceKey, cancellationToken);
        if (sourceKey == upload.PartialFileKey)
            files.Move(upload.PartialFileKey, fileKey);
        upload.FileKey = fileKey;
        upload.UploadedSize = upload.DeclaredSize;
        upload.Sha256 = sha256;
        upload.Status = ImportUploadStatus.Sealed;
        upload.SealedAt = DateTime.UtcNow;
        upload.UpdatedAt = upload.SealedAt.Value;
        await uow.SaveChangesAsync(cancellationToken);
        if (sourceKey == fileKey) TryDelete(upload.PartialFileKey);
        return ServiceResult<ImportUploadModel>.Success(ImportUploadModel.FromEntity(upload));
    }

    private static string FinalFileKey(ImportUploadEntity upload) => $"{upload.Id}.{upload.Format}";

    private async Task<ImportUploadEntity?> FindOwnedAndTouchAsync(
        long id,
        long userId,
        CancellationToken cancellationToken)
    {
        if (!await uow.ImportUploads.TouchOwnedAsync(id, userId, DateTime.UtcNow, cancellationToken))
            return null;
        return await uow.ImportUploads.FindOwnedAsync(id, userId, cancellationToken);
    }

    private async Task UpdateProgressAsync(
        ImportUploadEntity upload,
        long uploadedSize,
        CancellationToken cancellationToken)
    {
        var status = uploadedSize == upload.DeclaredSize
            ? ImportUploadStatus.Uploaded
            : ImportUploadStatus.Created;
        if (upload.UploadedSize == uploadedSize && upload.Status == status && upload.Sha256 == null) return;

        upload.UploadedSize = uploadedSize;
        upload.Sha256 = null;
        upload.Status = status;
        upload.UpdatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> ComputeSha256Async(string key, CancellationToken cancellationToken)
    {
        await using var input = files.OpenRead(key);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[65536];
        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken);
            if (read == 0) break;
            hash.AppendData(buffer, 0, read);
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private bool TryGetUser(out long userId, out ServiceError? error)
    {
        userId = currentUser.UserId;
        error = currentUser.IsAuthenticated && userId > 0
            ? null
            : ServiceError.Unauthorized("Authentication required.");
        return error == null;
    }

    private static string NormalizeContentType(string? contentType, string format) =>
        string.IsNullOrWhiteSpace(contentType)
            ? format == "xlsx"
                ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                : "text/csv"
            : contentType.Trim()[..Math.Min(contentType.Trim().Length, 150)];

    private static ServiceResult<ImportUploadModel> Invalid(string message, string target, string code) =>
        ServiceResult<ImportUploadModel>.Failure(ServiceError.Validation(message, target, code));

    private void TryDelete(string key)
    {
        try { files.Delete(key); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

}
