using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Persistence;
using Contracts.Common;
using Contracts.Protos.Auth;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Tests;

[Collection("api")]
public class login_otp_flow_test(host_auth host)
{
    [Fact]
    public async Task otp_login_consumes_code_and_rejects_reuse()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<AuthDbContext>();
        var user = new UserEntity
        {
            Username = $"otp_{Guid.NewGuid().ToString("N")[..12]}",
            Email = $"otp-{Guid.NewGuid():N}@example.com",
            DisplayName = "OTP Test",
            PasswordHash = PasswordHasher.Hash("valid-password"),
            IsActive = true
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var auth = services.GetRequiredService<IAuthService>();
        var store = services.GetRequiredService<ILoginOtpStore>();
        var request = new LoginCredential
        {
            Username = user.Email,
            IpAddress = "127.0.0.1",
            Mode = "otp",
            Code = "123456"
        };
        await store.StoreAsync(user.Id, "123456", TimeSpan.FromMinutes(10));

        var invalidRequest = request.Clone();
        invalidRequest.Code = "000000";
        (await auth.LoginAsync(invalidRequest)).ShouldFail("Invalid credentials");
        var result = (await auth.LoginAsync(request)).ShouldSucceed();
        Assert.NotEmpty(result.AccessToken);
        (await auth.LoginAsync(request)).ShouldFail("Invalid credentials");

        var response = (await auth.RequestLoginOtpAsync(new LoginOtpTarget
        {
            Email = $"  {user.Email.ToUpperInvariant()}  "
        })).ShouldSucceed();
        Assert.True(response.Accepted);
        var redis = services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        Assert.True(await redis.KeyExistsAsync($"auth:login-otp:user:{user.Id}"));
        await redis.KeyDeleteAsync($"auth:login-otp:user:{user.Id}");
    }

    [Fact]
    public async Task request_login_otp_returns_not_found_for_unknown_email()
    {
        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new Contracts.Protos.Auth.AuthGrpcService.AuthGrpcServiceClient(channel);

        var response = await client.RequestLoginOtpAsync(new LoginOtpTarget
        {
            Email = $"missing-{Guid.NewGuid():N}@example.com"
        });

        Assert.False(response.Result.Success);
        Assert.Equal(404, response.Result.StatusCode);
        Assert.Contains(response.Result.Errors, error => error.Message == "Email không tồn tại trong hệ thống.");
    }

    [Fact]
    public async Task otp_expires_after_five_wrong_attempts_without_extending_lifetime()
    {
        using var scope = host.Host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ILoginOtpStore>();
        var database = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        var userId = Random.Shared.NextInt64(1_000_000_000, long.MaxValue);
        var key = $"auth:login-otp:user:{userId}";

        try
        {
            await store.StoreAsync(userId, "123456", TimeSpan.FromMinutes(10));
            var originalLifetime = await database.KeyTimeToLiveAsync(key);
            for (var attempt = 0; attempt < 4; attempt++)
                Assert.False(await store.ConsumeAsync(userId, "000000"));

            Assert.True(await database.KeyExistsAsync(key));
            Assert.True(await database.KeyTimeToLiveAsync(key) <= originalLifetime);
            Assert.False(await store.ConsumeAsync(userId, "000000"));
            Assert.False(await store.ConsumeAsync(userId, "123456"));
        }
        finally
        {
            await database.KeyDeleteAsync(key);
        }
    }

    [Fact]
    public async Task concurrent_attempts_can_consume_otp_only_once()
    {
        using var scope = host.Host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ILoginOtpStore>();
        var database = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        var userId = Random.Shared.NextInt64(1_000_000_000, long.MaxValue);
        var key = $"auth:login-otp:user:{userId}";

        try
        {
            await store.StoreAsync(userId, "123456", TimeSpan.FromMinutes(10));
            var attempts = await Task.WhenAll(Enumerable.Range(0, 10)
                .Select(_ => store.ConsumeAsync(userId, "123456")));
            Assert.Single(attempts, success => success);
        }
        finally
        {
            await database.KeyDeleteAsync(key);
        }
    }
}
