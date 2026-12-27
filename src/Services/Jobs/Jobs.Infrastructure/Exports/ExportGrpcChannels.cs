using Jobs.Application.Configurations;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Options;

namespace Jobs.Infrastructure.Exports;

public sealed class ExportGrpcChannels : IDisposable
{
    public ExportGrpcChannels(IOptions<JobsOptions> options)
    {
        Auth = GrpcChannel.ForAddress(options.Value.AuthSourceUrl);
        Jobs = GrpcChannel.ForAddress(options.Value.JobsSourceUrl);
        Post = GrpcChannel.ForAddress(options.Value.PostSourceUrl);
        Notification = GrpcChannel.ForAddress(options.Value.NotificationSourceUrl);
    }

    public GrpcChannel Auth { get; }
    public GrpcChannel Jobs { get; }
    public GrpcChannel Post { get; }
    public GrpcChannel Notification { get; }

    public CallInvoker GetInvoker(string source) => source switch
    {
        "auth" => Auth.CreateCallInvoker(),
        "jobs" => Jobs.CreateCallInvoker(),
        "post" => Post.CreateCallInvoker(),
        "notification" => Notification.CreateCallInvoker(),
        _ => throw new InvalidOperationException($"Export source '{source}' is not configured.")
    };

    public void Dispose()
    {
        Auth.Dispose();
        Jobs.Dispose();
        Post.Dispose();
        Notification.Dispose();
    }
}
