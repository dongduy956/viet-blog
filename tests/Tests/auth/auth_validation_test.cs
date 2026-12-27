using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Auth.Application.Interfaces;
using Auth.Application.Services;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Persistence;
using Contracts.Events;
using Contracts.Protos.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Tests;

[Collection("api")]
public class auth_validation_test(host_auth host)
{
    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1234567")]
    [InlineData("        ")]
    public async Task register_rejects_weak_password_before_any_side_effect(string password)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var database = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var email = $"weak-{suffix}@example.com";

        var result = await service.RegisterAsync(new Registration
        {
            Email = email,
            Username = $"weak_{suffix}",
            DisplayName = "Weak Password",
            Password = password
        });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal(400, error.StatusCode);
        Assert.Equal("weak_password", error.Code);
        Assert.Equal("password", error.Target);
        Assert.Equal("Password must contain at least 8 characters", error.Message);
        Assert.False(await database.Users.IgnoreQueryFilters().AnyAsync(user => user.Email == email));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task forgot_password_has_identical_response_and_only_sends_for_active_accounts(
        bool exists, bool active, bool deleted)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<AuthDbContext>();
        var redis = services.GetRequiredService<IConnectionMultiplexer>().GetDatabase();
        var publisher = new RecordingMailEventPublisher();
        var service = CreateAuthService(scope, publisher);
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var email = $"forgot-{suffix}@example.com";
        UserEntity? user = null;
        if (exists)
        {
            var now = DateTime.UtcNow;
            user = new UserEntity
            {
                Email = email,
                Username = $"forgot_{suffix}",
                DisplayName = "Reader",
                PasswordHash = "not-used",
                IsActive = active,
                DeletedAt = deleted ? now : null,
                CreatedAt = now,
                UpdatedAt = now
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
        }

        var resetKeys = new List<RedisKey>();
        try
        {
            var result = await service.ForgotPasswordAsync(new AccountIdentity
            {
                Email = $"  {email.ToUpperInvariant()}  "
            });

            Assert.True(result.IsSuccess);
            Assert.Empty(result.Errors);
            Assert.True(result.Value!.Accepted);
            using var response = JsonDocument.Parse(result.ToJson());
            Assert.True(response.RootElement.GetProperty("data").GetProperty("accepted").GetBoolean());
            Assert.False(response.RootElement.GetProperty("hasError").GetBoolean());
            Assert.Empty(response.RootElement.GetProperty("errors").EnumerateArray());

            if (user is null)
            {
                Assert.Empty(publisher.Events);
                return;
            }

            var userKey = (RedisKey)$"auth:password-reset:user:{user.Id}";
            resetKeys.Add(userKey);
            var userValue = await redis.StringGetAsync(userKey);
            if (!active || deleted)
            {
                Assert.False(userValue.HasValue);
                Assert.Empty(publisher.Events);
                return;
            }

            Assert.True(userValue.HasValue);
            var userParts = userValue.ToString().Split('|', 2);
            Assert.Equal(2, userParts.Length);
            var tokenHash = userParts[0];
            var emailKey = (RedisKey)userParts[1];
            var tokenKey = (RedisKey)$"auth:password-reset:token:{tokenHash}";
            resetKeys.Add(emailKey);
            resetKeys.Add(tokenKey);
            Assert.Equal($"{user.Id}|{emailKey}", await redis.StringGetAsync(tokenKey));

            var stored = (await redis.StringGetAsync(emailKey)).ToString().Split('|', 4);
            Assert.Equal(4, stored.Length);
            Assert.Equal(user.Id.ToString(), stored[0]);
            Assert.Equal(tokenHash, stored[1]);
            Assert.Equal("5", stored[3]);

            var mail = Assert.Single(publisher.Events);
            Assert.Equal(MailEventActions.ResetPassword, mail.Action);
            Assert.Equal(user.Email, mail.RecipientEmail);
            var data = Assert.IsType<ResetPasswordMailData>(mail.Data);
            Assert.Matches("^[0-9]{6}$", data.ResetCode);
            Assert.Equal(10, data.ExpiresInMinutes);
            Assert.Equal(email, GetQueryValue(data.ResetUrl, "email"));
            Assert.Equal(tokenHash, HashText(GetQueryValue(data.ResetUrl, "token")));
            Assert.Equal(stored[2], HashText(data.ResetCode));
            Assert.InRange(data.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(9), DateTime.UtcNow.AddMinutes(10).AddSeconds(5));
            var lifetime = await redis.KeyTimeToLiveAsync(tokenKey);
            Assert.NotNull(lifetime);
            Assert.InRange(lifetime.Value.TotalMinutes, 9, 10);
        }
        finally
        {
            if (resetKeys.Count > 0)
                await redis.KeyDeleteAsync(resetKeys.Distinct().ToArray());
        }
    }

    private static AuthService CreateAuthService(IServiceScope scope, IMailEventPublisher publisher)
        => new(
            scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>(),
            scope.ServiceProvider.GetRequiredService<IJwtService>(),
            publisher,
            scope.ServiceProvider.GetRequiredService<IPasswordResetStore>(),
            scope.ServiceProvider.GetRequiredService<ILoginOtpStore>(),
            scope.ServiceProvider.GetRequiredService<IConfiguration>(),
            scope.ServiceProvider.GetRequiredService<IMediaGrpcClientService>());

    private static string GetQueryValue(string url, string key)
    {
        foreach (var component in new Uri(url).Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = component.Split('=', 2);
            if (pair.Length == 2 && pair[0] == key)
                return Uri.UnescapeDataString(pair[1]);
        }

        throw new InvalidOperationException($"Query parameter '{key}' was not found.");
    }

    private static string HashText(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private sealed class RecordingMailEventPublisher : IMailEventPublisher
    {
        public List<MailEvent> Events { get; } = [];

        public Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default)
        {
            Events.Add(mailEvent);
            return Task.CompletedTask;
        }
    }
}
