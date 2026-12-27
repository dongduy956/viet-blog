using Auth.Domain.Interfaces;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class token_validation_test(host_auth host)
{
    [Fact]
    public async Task validate_token_enforces_requested_module_permission()
    {
        using var scope = host.Host.Services.CreateScope();
        var jwtService = scope.ServiceProvider.GetRequiredService<IJwtService>();
        var accessToken = jwtService.GenerateAccessToken(
            42,
            "alice",
            "alice@example.com",
            new Dictionary<string, long> { ["posts"] = 3 });

        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new Contracts.Protos.Auth.AuthGrpcService.AuthGrpcServiceClient(channel);

        var allowed = await client.ValidateTokenAsync(new Contracts.Protos.Auth.Token
        {
            AccessToken = accessToken,
            Module = "posts",
            RequiredActionBit = 2
        });
        var denied = await client.ValidateTokenAsync(new Contracts.Protos.Auth.Token
        {
            AccessToken = accessToken,
            Module = "posts",
            RequiredActionBit = 4
        });
        var incompleteRequirement = await client.ValidateTokenAsync(new Contracts.Protos.Auth.Token
        {
            AccessToken = accessToken,
            Module = "posts"
        });

        Assert.True(allowed.IsValid);
        Assert.False(denied.IsValid);
        Assert.False(incompleteRequirement.IsValid);
    }
}
