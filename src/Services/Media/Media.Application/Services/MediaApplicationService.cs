using Contracts.Common;
using Contracts.Protos.Media;
using Contracts.Results;
using Media.Application.Interfaces;
using Media.Domain.Entities;
using Media.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Media.Application.Services;

public class MediaApplicationService(
    IMediaUnitOfWork uow,
    IFileStorageService storage)
    : IMediaApplicationService
{
    private const int MaxFileSize = 10 * 1024 * 1024;
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp", "image/gif", "application/pdf"
    };

    public async Task<ServiceResult<UploadedFile>> UploadAsync(
        FileUpload request,
        long uploaderId,
        CancellationToken ct = default)
    {
        if (request.FileContent.Length is 0 or > MaxFileSize)
            return ServiceResult<UploadedFile>.Failure(
                ServiceError.Validation(
                    "File must be between 1 byte and 10 MB", "fileContent", "invalid_file_size"));
        if (string.IsNullOrWhiteSpace(request.FileName))
            return ServiceResult<UploadedFile>.Failure(
                ServiceError.Validation("File name is required", "fileName", "file_name_required"));
        if (!AllowedMimeTypes.Contains(request.MimeType))
            return ServiceResult<UploadedFile>.Failure(
                ServiceError.Validation("Unsupported file type", "mimeType", "unsupported_file_type"));
        if (uploaderId <= 0)
            return ServiceResult<UploadedFile>.Failure(ServiceError.Unauthorized());

        var fileContent = request.FileContent.ToByteArray();
        StoredFile stored;
        try
        {
            stored = await storage.UploadAsync(request.FileName, fileContent, request.MimeType, ct);
        }
        catch (StorageException exception)
        {
            return ServiceResult<UploadedFile>.Failure(exception.FileRejected
                ? ServiceError.Validation(
                    "The file is damaged, has the wrong type or is larger than 25 megapixels",
                    "fileContent", "invalid_file_content")
                : StorageUnavailable);
        }

        var mediaFile = new MediaFileEntity
        {
            UploaderId = uploaderId,
            StorageProvider = stored.Provider,
            StorageKey = stored.StorageKey,
            FileName = request.FileName,
            OriginalFileName = request.FileName,
            Url = stored.Url,
            MimeType = request.MimeType,
            FileSize = fileContent.Length,
            Width = stored.Width,
            Height = stored.Height,
            AltText = string.IsNullOrEmpty(request.AltText) ? null : request.AltText,
            Caption = string.IsNullOrEmpty(request.Caption) ? null : request.Caption,
            CreatedAt = DateTime.UtcNow
        };

        var result = await uow.MediaFiles.AddAsync(mediaFile, ct);
        await uow.SaveChangesAsync(ct);
        return ServiceResult<UploadedFile>.Success(new UploadedFile
        {
            Id = result.Id,
            Url = result.Url,
            FileName = result.FileName,
            MimeType = result.MimeType,
            FileSize = result.FileSize
        });
    }

    public async Task<ServiceResult<FileDetail>> GetFileAsync(
        FileLookup request,
        CancellationToken ct = default)
    {
        var file = request.Id > 0 ? await uow.MediaFiles.GetByIdAsync(request.Id, ct) : null;
        if (file == null)
            return ServiceResult<FileDetail>.Failure(
                ServiceError.NotFound("File not found", "file_not_found"));

        return ServiceResult<FileDetail>.Success(new FileDetail
        {
            Id = file.Id,
            Url = file.Url,
            FileName = file.FileName,
            MimeType = file.MimeType,
            FileSize = file.FileSize,
            Width = file.Width ?? 0,
            Height = file.Height ?? 0,
            AltText = file.AltText ?? string.Empty,
            Caption = file.Caption ?? string.Empty
        });
    }

    public async Task<ServiceResult<FileCollection>> GetFilesAsync(
        FileBatch request,
        CancellationToken ct = default)
    {
        if (request.Ids.Count > 100)
            return ServiceResult<FileCollection>.Failure(
                ServiceError.Validation("At most 100 file IDs are allowed.", "ids", "too_many_file_ids"));

        var response = new FileCollection();
        var fileIds = request.Ids.Where(id => id > 0).Distinct().ToArray();
        if (fileIds.Length == 0)
            return ServiceResult<FileCollection>.Success(response);

        var files = await uow.MediaFiles.Query().AsNoTracking()
            .Where(file => fileIds.Contains(file.Id))
            .ToListAsync(ct);
        response.Files.AddRange(files.Select(ToMessage));
        return ServiceResult<FileCollection>.Success(response);
    }

    public async Task<ServiceResult<FileCatalog>> ListAsync(
        FileParams request,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrEmpty(request.Before) && !string.IsNullOrEmpty(request.After))
            return ServiceResult<FileCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<FileCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        var limit = Math.Clamp(request.Limit > 0 ? request.Limit : 24, 1, 100);
        var largestFirst = request.SortBy == "size";
        if (largestFirst && !string.IsNullOrEmpty(cursor))
            return ServiceResult<FileCatalog>.Failure(
                ServiceError.Validation("Sorting by size has no cursor.", "sortBy", "invalid_sort"));
        var (files, totalCount) = await uow.MediaFiles.ListAsync(
            request.Before,
            request.After,
            limit,
            request.Search,
            request.MimeType,
            request.HasUploaderId ? request.UploaderId : null,
            largestFirst,
            ct);
        if (largestFirst)
        {
            var largest = new FileCatalog { TotalCount = totalCount };
            largest.Files.AddRange(files.Take(limit).Select(ToMessage));
            return ServiceResult<FileCatalog>.Success(largest);
        }

        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        string EncodeCursor(MediaFileEntity file) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = file.CreatedAt.Ticks,
            LastId = file.Id
        });
        var page = CursorPagination.ProcessPage(files, limit, hasAfter, hasBefore, EncodeCursor);
        var response = new FileCatalog
        {
            Before = page.BeforeCursor ?? string.Empty,
            After = page.AfterCursor ?? string.Empty,
            TotalCount = totalCount
        };
        response.Files.AddRange(page.Items.Select(ToMessage));
        return ServiceResult<FileCatalog>.Success(response);
    }

    public async Task<ServiceResult<DeleteFileResult>> DeleteAsync(
        FileLookup request,
        CancellationToken ct = default)
    {
        var file = request.Id > 0 ? await uow.MediaFiles.GetByIdAsync(request.Id, ct) : null;
        if (file == null)
            return ServiceResult<DeleteFileResult>.Failure(
                ServiceError.NotFound("File not found", "file_not_found"));

        try
        {
            await storage.DeleteAsync(file.StorageProvider, file.StorageKey, ct);
        }
        catch (StorageException)
        {
            return ServiceResult<DeleteFileResult>.Failure(StorageUnavailable);
        }

        await uow.MediaFiles.DeleteAsync(file, ct);
        await uow.SaveChangesAsync(ct);
        return ServiceResult<DeleteFileResult>.Success(new DeleteFileResult { Success = true });
    }

    private static ServiceError StorageUnavailable =>
        new(503, "storage_unavailable", "File storage is unavailable. Try again later.");

    private static MediaFileMessage ToMessage(MediaFileEntity file) => new()
    {
        Id = file.Id,
        UploaderId = file.UploaderId ?? 0,
        Url = file.Url,
        FileName = file.FileName,
        OriginalFileName = file.OriginalFileName,
        MimeType = file.MimeType,
        FileSize = file.FileSize,
        Width = file.Width ?? 0,
        Height = file.Height ?? 0,
        AltText = file.AltText ?? string.Empty,
        Caption = file.Caption ?? string.Empty,
        CreatedAt = file.CreatedAt.ToString("O")
    };

    private static bool TryDecodeCursor(string cursor)
    {
        try
        {
            CursorHelper.Decode<CursorPayload>(cursor);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
