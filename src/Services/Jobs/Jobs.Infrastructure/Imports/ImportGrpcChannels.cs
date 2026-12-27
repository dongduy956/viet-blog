using Jobs.Application.Configurations;
using Grpc.Net.Client;
using Microsoft.Extensions.Options;

namespace Jobs.Infrastructure.Imports;

public sealed class ImportGrpcChannels : IDisposable
{
    public ImportGrpcChannels(IOptions<JobsOptions> options)
    {
        Auth = GrpcChannel.ForAddress(options.Value.AuthSourceUrl);
        Post = GrpcChannel.ForAddress(options.Value.PostSourceUrl);
    }

    public GrpcChannel Auth { get; }
    public GrpcChannel Post { get; }

    public void Dispose()
    {
        Auth.Dispose();
        Post.Dispose();
    }
}
