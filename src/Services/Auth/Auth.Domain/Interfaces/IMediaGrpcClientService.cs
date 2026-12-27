namespace Auth.Domain.Interfaces;

public record MediaUploadResult(long FileId, string Url);

public interface IMediaGrpcClientService
{
    Task<MediaUploadResult?> UploadAvatarAsync(byte[] fileContent, string fileName, string mimeType, long uploaderId,
        CancellationToken cancellationToken = default);
    Task<MediaUploadResult?> GetFileAsync(long fileId, CancellationToken cancellationToken = default);
    Task<List<MediaUploadResult>> GetFilesAsync(IReadOnlyCollection<long> fileIds,
        CancellationToken cancellationToken = default);
}
