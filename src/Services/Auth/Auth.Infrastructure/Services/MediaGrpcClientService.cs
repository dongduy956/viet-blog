using Auth.Domain.Interfaces;
using Contracts.Configurations;
using Contracts.Protos.Media;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Auth.Infrastructure.Services;

public class MediaGrpcClientService(
    IOptions<GrpcOptions> grpcOptions,
    IOptions<MediaUploadAuthorizationOptions> uploadAuthorizationOptions,
    IHttpContextAccessor httpContextAccessor) : IMediaGrpcClientService
{
    public async Task<MediaUploadResult?> UploadAvatarAsync(
        byte[] fileContent, string fileName, string mimeType, long uploaderId,
        CancellationToken cancellationToken = default)
    {
        using var channel = GrpcChannel.ForAddress(grpcOptions.Value.Media);
        var client = new MediaGrpcService.MediaGrpcServiceClient(channel);

        var response = await client.UploadFileAsync(new FileUpload
        {
            FileContent = ByteString.CopyFrom(fileContent),
            FileName = fileName,
            MimeType = mimeType,
            UploaderId = uploaderId
        }, headers: CreateHeaders(includeUploadServiceKey: true), cancellationToken: cancellationToken);

        // Media reports a refused or failed upload in the result, without a file ID.
        return response.Id > 0 ? new MediaUploadResult(response.Id, response.Url) : null;
    }

    public async Task<MediaUploadResult?> GetFileAsync(
        long fileId, CancellationToken cancellationToken = default)
    {
        using var channel = GrpcChannel.ForAddress(grpcOptions.Value.Media);
        var client = new MediaGrpcService.MediaGrpcServiceClient(channel);

        try
        {
            var response = await client.GetFileAsync(
                new FileLookup { Id = fileId },
                headers: CreateHeaders(),
                cancellationToken: cancellationToken);

            return new MediaUploadResult(response.Id, response.Url);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<List<MediaUploadResult>> GetFilesAsync(
        IReadOnlyCollection<long> fileIds, CancellationToken cancellationToken = default)
    {
        if (fileIds.Count == 0) return [];
        using var channel = GrpcChannel.ForAddress(grpcOptions.Value.Media);
        var client = new MediaGrpcService.MediaGrpcServiceClient(channel);
        var request = new FileBatch();
        request.Ids.AddRange(fileIds.Distinct());
        var response = await client.GetFilesAsync(request,
            headers: CreateHeaders(), cancellationToken: cancellationToken);
        return response.Files.Select(file => new MediaUploadResult(file.Id, file.Url)).ToList();
    }

    private Metadata CreateHeaders(bool includeUploadServiceKey = false)
    {
        var headers = new Metadata();
        var authorization = httpContextAccessor.HttpContext?.Request.Headers.Authorization.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(authorization))
            headers.Add("authorization", authorization);
        if (includeUploadServiceKey)
        {
            headers.Add(
                MediaUploadAuthorizationOptions.KeyHeader,
                uploadAuthorizationOptions.Value.ServiceKey);
        }
        return headers;
    }
}

