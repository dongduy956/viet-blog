using Contracts.Configurations;
using Contracts.Protos.Auth;
using Contracts.Protos.Media;
using Grpc.Net.Client;
using Microsoft.Extensions.Options;

namespace Contracts.Common;

public interface IExportRelationResolver
{
    Task<IReadOnlyDictionary<long, string>> GetUserNamesAsync(
        IEnumerable<long> userIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<long, string>> GetMediaNamesAsync(
        IEnumerable<long> mediaIds,
        CancellationToken cancellationToken = default);
}

public sealed class ExportRelationResolver : IExportRelationResolver, IDisposable
{
    private const int BatchSize = 100;
    private readonly GrpcChannel? authChannel;
    private readonly GrpcChannel? mediaChannel;
    private readonly UserGrpcService.UserGrpcServiceClient? users;
    private readonly MediaGrpcService.MediaGrpcServiceClient? media;
    private readonly Dictionary<long, string> userNames = [];
    private readonly Dictionary<long, string> mediaNames = [];

    public ExportRelationResolver(IOptions<GrpcOptions> options)
    {
        if (!string.IsNullOrWhiteSpace(options.Value.Auth))
        {
            authChannel = GrpcChannel.ForAddress(options.Value.Auth);
            users = new UserGrpcService.UserGrpcServiceClient(authChannel);
        }

        if (!string.IsNullOrWhiteSpace(options.Value.Media))
        {
            mediaChannel = GrpcChannel.ForAddress(options.Value.Media);
            media = new MediaGrpcService.MediaGrpcServiceClient(mediaChannel);
        }
    }

    public async Task<IReadOnlyDictionary<long, string>> GetUserNamesAsync(
        IEnumerable<long> userIds,
        CancellationToken cancellationToken = default)
    {
        var ids = NormalizeIds(userIds);
        if (ids.Length == 0) return userNames;
        if (users is null)
            throw new InvalidOperationException("Auth gRPC address is not configured.");

        foreach (var batch in ids.Where(id => !userNames.ContainsKey(id)).Chunk(BatchSize))
        {
            var request = new PublicUserQuery { Limit = BatchSize };
            request.Ids.AddRange(batch);
            var response = await users.ListPublicUsersAsync(
                request,
                cancellationToken: cancellationToken);
            ThrowIfFailed(response.Result, "user");
            foreach (var user in response.Users)
            {
                userNames[user.Id] = !string.IsNullOrWhiteSpace(user.DisplayName)
                    ? user.DisplayName
                    : user.Username;
            }
            foreach (var id in batch)
                userNames.TryAdd(id, string.Empty);
        }

        return userNames;
    }

    public async Task<IReadOnlyDictionary<long, string>> GetMediaNamesAsync(
        IEnumerable<long> mediaIds,
        CancellationToken cancellationToken = default)
    {
        var ids = NormalizeIds(mediaIds);
        if (ids.Length == 0) return mediaNames;
        if (media is null)
            throw new InvalidOperationException("Media gRPC address is not configured.");

        foreach (var batch in ids.Where(id => !mediaNames.ContainsKey(id)).Chunk(BatchSize))
        {
            var request = new FileBatch();
            request.Ids.AddRange(batch);
            var response = await media.GetFilesAsync(
                request,
                cancellationToken: cancellationToken);
            ThrowIfFailed(response.Result, "media");
            foreach (var file in response.Files)
            {
                mediaNames[file.Id] = !string.IsNullOrWhiteSpace(file.OriginalFileName)
                    ? file.OriginalFileName
                    : !string.IsNullOrWhiteSpace(file.FileName)
                        ? file.FileName
                        : file.Url;
            }
            foreach (var id in batch)
                mediaNames.TryAdd(id, string.Empty);
        }

        return mediaNames;
    }

    public void Dispose()
    {
        authChannel?.Dispose();
        mediaChannel?.Dispose();
    }

    private static long[] NormalizeIds(IEnumerable<long> ids) =>
        ids.Where(id => id > 0).Distinct().ToArray();

    private static void ThrowIfFailed(
        Protos.Common.ResponseResult? result,
        string relation)
    {
        if (result is null || result.Success) return;
        var message = result.Errors.FirstOrDefault()?.Message;
        throw new InvalidOperationException(
            string.IsNullOrWhiteSpace(message)
                ? $"Export {relation} lookup failed with status {result.StatusCode}."
                : message);
    }
}
