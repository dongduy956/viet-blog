using System.Diagnostics;
using Contracts.Common;
using Contracts.Protos.Reporting;
using Contracts.Results;
using Grpc.Core;
using Grpc.Health.V1;
using Grpc.Net.ClientFactory;

namespace Reporting.Application.Services;

/// <summary>Asks every backend service right now whether it is running.</summary>
public sealed class SystemHealthService(GrpcClientFactory clients, ICurrentUser currentUser)
{
    public static readonly string[] Services =
        ["Auth", "Post", "Media", "Notification", "Jobs", "Reporting", "Assistant"];

    public static string ClientName(string service) => $"health-{service}";

    public async Task<ServiceResult<SystemHealth>> GetAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("settings:1"))
            return ServiceResult<SystemHealth>.Failure(ServiceError.Forbidden());

        var response = new SystemHealth { CheckedAt = DateTime.UtcNow.ToString("O") };
        response.Services.AddRange(await Task.WhenAll(
            Services.Select(service => CheckAsync(service, cancellationToken))));
        return ServiceResult<SystemHealth>.Success(response);
    }

    private async Task<ServiceHealth> CheckAsync(string service, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        string status;
        try
        {
            var reply = await clients.CreateClient<Health.HealthClient>(ClientName(service)).CheckAsync(
                new HealthCheckRequest(), deadline: DateTime.UtcNow.AddSeconds(3), cancellationToken: cancellationToken);
            status = reply.Status == HealthCheckResponse.Types.ServingStatus.Serving ? "healthy" : "unhealthy";
        }
        catch (RpcException) when (!cancellationToken.IsCancellationRequested)
        {
            status = "unreachable";
        }
        return new ServiceHealth
        {
            Service = service,
            Status = status,
            Milliseconds = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds
        };
    }
}
