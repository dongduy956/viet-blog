using System.Runtime.CompilerServices;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Options;
using Post.Domain.Interfaces;

namespace Post.Infrastructure.Messaging;

public sealed class FollowerDirectory(
    IOptions<GrpcOptions> addresses,
    IOptions<ExportSourceOptions> exports) : IFollowerDirectory, IDisposable
{
    private readonly GrpcChannel channel = GrpcChannel.ForAddress(addresses.Value.Auth);

    public async IAsyncEnumerable<IReadOnlyList<long>> GetFollowerIdsAsync(
        long authorId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var call = new FollowerExportGrpcService.FollowerExportGrpcServiceClient(channel).StreamFollowerIds(
            new FollowerExportQuery { UserId = authorId },
            new Metadata { { ExportSourceOptions.KeyHeader, exports.Value.ServiceKey } },
            cancellationToken: cancellationToken);
        await foreach (var batch in call.ResponseStream.ReadAllAsync(cancellationToken))
            yield return batch.UserIds;
    }

    public void Dispose() => channel.Dispose();
}
