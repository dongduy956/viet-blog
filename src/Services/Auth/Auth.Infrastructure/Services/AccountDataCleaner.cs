using Auth.Domain.Interfaces;
using Contracts.Configurations;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Contracts.Results;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Auth.Infrastructure.Services;

/// <summary>Asks the other services with the token of the person, so they decide themselves whose data to forget.</summary>
public sealed class AccountDataCleaner(
    IOptions<GrpcOptions> addresses,
    IHttpContextAccessor httpContextAccessor) : IAccountDataCleaner
{
    public async Task ForgetCallerAsync(CancellationToken cancellationToken = default)
    {
        var headers = new Metadata
        {
            { "authorization", httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString() ?? string.Empty }
        };
        var deadline = DateTime.UtcNow.AddSeconds(20);
        using var notifications = GrpcChannel.ForAddress(Address(addresses.Value.Notification, "Notification"));
        ThrowIfFailed(await new NotificationGrpcService.NotificationGrpcServiceClient(notifications)
            .ForgetMeAsync(new ForgetMeCommand(), headers, deadline, cancellationToken));
        using var posts = GrpcChannel.ForAddress(Address(addresses.Value.Post, "Post"));
        ThrowIfFailed(await new PostGrpcService.PostGrpcServiceClient(posts)
            .ForgetMeAsync(new ForgetMeRequest(), headers, deadline, cancellationToken));
    }

    private static string Address(string value, string service) => string.IsNullOrWhiteSpace(value)
        ? throw new InvalidOperationException($"Grpc:{service} is not configured.")
        : value;

    private static void ThrowIfFailed(IMessage response)
    {
        if (response.GetResponseResult() is { Success: false } failure)
            throw new InvalidOperationException(failure.Errors.FirstOrDefault()?.Message ?? "The service refused.");
    }
}
