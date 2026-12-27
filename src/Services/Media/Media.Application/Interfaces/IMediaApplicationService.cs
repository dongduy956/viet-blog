using Contracts.Protos.Media;
using Contracts.Results;

namespace Media.Application.Interfaces;

public interface IMediaApplicationService
{
    Task<ServiceResult<UploadedFile>> UploadAsync(
        FileUpload request,
        long uploaderId,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<FileDetail>> GetFileAsync(
        FileLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<FileCollection>> GetFilesAsync(
        FileBatch request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<FileCatalog>> ListAsync(
        FileParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteFileResult>> DeleteAsync(
        FileLookup request,
        CancellationToken cancellationToken = default);
}

