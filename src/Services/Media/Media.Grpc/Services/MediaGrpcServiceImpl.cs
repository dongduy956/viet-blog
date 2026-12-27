using System.Security.Cryptography;
using System.Text;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Media;
using Contracts.Results;
using Media.Application.Interfaces;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Media.Grpc.Services;

public class MediaGrpcServiceImpl(
    IMediaApplicationService mediaService,
    ICurrentUser currentUser,
    IOptions<MediaUploadAuthorizationOptions> uploadAuthorizationOptions)
    : MediaGrpcService.MediaGrpcServiceBase
{
    public override async Task<UploadedFile> UploadFile(
        FileUpload request,
        ServerCallContext context)
    {
        var canCreateMedia = currentUser.HasPermission("media:2");
        var trustedAuthService = HasTrustedUploadServiceKey(
            context.RequestHeaders,
            uploadAuthorizationOptions.Value.ServiceKey);
        if (!canCreateMedia && !trustedAuthService)
        {
            if (currentUser.IsAuthenticated)
                return ServiceResult<UploadedFile>
                    .Failure(ServiceError.Forbidden())
                    .ToGrpcResponse(response => response);

            return ServiceResult<UploadedFile>
                .Failure(ServiceError.Unauthorized())
                .ToGrpcResponse(response => response);
        }

        if (!canCreateMedia)
        {
            if (request.UploaderId <= 0 ||
                request.FileContent.Length == 0 ||
                request.FileContent.Length > 2 * 1024 * 1024 ||
                request.MimeType is not ("image/jpeg" or "image/png" or "image/webp"))
            {
                return ServiceResult<UploadedFile>
                    .Failure(ServiceError.Validation(
                        "Invalid avatar image", "fileContent", "invalid_avatar_image"))
                    .ToGrpcResponse(response => response);
            }
        }

        var result = await mediaService.UploadAsync(
            request,
            canCreateMedia ? currentUser.UserId : request.UploaderId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<FileDetail> GetFile(
        FileLookup request,
        ServerCallContext context)
    {
        var result = await mediaService.GetFileAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<FileCollection> GetFiles(
        FileBatch request,
        ServerCallContext context)
    {
        var result = await mediaService.GetFilesAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<FileUrls> GetFileUrls(
        FileBatch request,
        ServerCallContext context)
    {
        var result = await mediaService.GetFilesAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(batch =>
        {
            var response = new FileUrls();
            foreach (var file in batch.Files)
                response.Urls[file.Id] = file.Url;
            return response;
        });
    }

    public override async Task<FileCatalog> GetFilesCatalog(
        FileParams request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("media:1"))
            return ServiceResult<FileCatalog>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await mediaService.ListAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<DeleteFileResult> DeleteFile(
        FileLookup request,
        ServerCallContext context)
    {
        if (!currentUser.HasPermission("media:8"))
            return ServiceResult<DeleteFileResult>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await mediaService.DeleteAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    private static bool HasTrustedUploadServiceKey(Metadata headers, string expectedKey)
    {
        var providedKey = headers.FirstOrDefault(header =>
            string.Equals(
                header.Key,
                MediaUploadAuthorizationOptions.KeyHeader,
                StringComparison.OrdinalIgnoreCase))?.Value;
        if (string.IsNullOrWhiteSpace(providedKey) || providedKey.Length != expectedKey.Length)
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(providedKey),
            Encoding.UTF8.GetBytes(expectedKey));
    }
}

