using System.Globalization;
using Contracts.Results;
using Jobs.Domain.Entities;

namespace Jobs.Application.Interfaces;

public interface IImportUploadService
{
    Task<ServiceResult<ImportUploadModel>> CreateAsync(
        ImportUploadCreation request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ImportUploadModel>> GetAsync(
        long id,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ImportUploadModel>> UploadAsync(
        long id,
        long offset,
        Stream content,
        long? contentLength,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ImportUploadModel>> SealAsync(
        long id,
        CancellationToken cancellationToken = default);
}

public sealed record ImportUploadCreation(
    string ResourceType,
    string FileName,
    string ContentType,
    long FileSize);

public sealed record ImportUploadModel(
    string Id,
    string ResourceType,
    string Format,
    string FileName,
    string ContentType,
    long FileSize,
    long UploadedSize,
    string Sha256,
    string Status)
{
    public static ImportUploadModel FromEntity(ImportUploadEntity upload) => new(
        upload.Id.ToString(CultureInfo.InvariantCulture),
        upload.ResourceType,
        upload.Format,
        upload.OriginalFileName,
        upload.ContentType,
        upload.DeclaredSize,
        upload.UploadedSize,
        upload.Sha256 ?? string.Empty,
        upload.Status.ToString());
}
