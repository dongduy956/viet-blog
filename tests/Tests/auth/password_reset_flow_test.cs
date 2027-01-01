using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Persistence;
using Contracts.Common;
using Contracts.Protos.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Tests;

[Collection("api")]
public class password_reset_flow_test(host_auth host)
{
    [Fact]
    public async Task forgot_password_normalizes_email_and_stores_request()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var user = await CreateUserAsync(services);
        var authService = services.GetRequiredService<IAuthService>();
        var redis = services.GetRequiredService<IConnectionMultiplexer>();

        var response = (await authService.ForgotPasswordAsync(new AccountIdentity
        {
            Email = $"  {user.Email.ToUpperInvariant()}  "
        })).ShouldSucceed();

        Assert.True(response.Accepted);
        var database = redis.GetDatabase();
        var userKey = $"auth:password-reset:user:{user.Id}";
        var userValue = await database.StringGetAsync(userKey);
        Assert.True(userValue.HasValue);
        var userParts = userValue.ToString().Split('|', 2);
        Assert.Equal(2, userParts.Length);
        var tokenHash = userParts[0];
        var emailKey = userParts[1];
        var tokenKey = $"auth:password-reset:token:{tokenHash}";
        Assert.Equal($"{user.Id}|{emailKey}", await database.StringGetAsync(tokenKey));
        var stored = await database.StringGetAsync(emailKey);
        Assert.StartsWith($"{user.Id}|{tokenHash}|", stored.ToString());
        Assert.EndsWith("|5", stored.ToString());
        var lifetime = await database.KeyTimeToLiveAsync(tokenKey);
        Assert.NotNull(lifetime);
        Assert.InRange(lifetime.Value.TotalMinutes, 9, 10);

        await database.KeyDeleteAsync([userKey, tokenKey, (RedisKey)emailKey]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task forgot_password_accepts_missing_or_inactive_accounts_without_storing_request(bool inactive, bool deleted)
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<AuthDbContext>();
        var authService = services.GetRequiredService<IAuthService>();
        var redis = services.GetRequiredService<IConnectionMultiplexer>();
        UserEntity? user = null;
        if (inactive || deleted)
        {
            user = await CreateUserAsync(services);
            user.IsActive = !inactive;
            user.DeletedAt = deleted ? DateTime.UtcNow : null;
            await context.SaveChangesAsync();
        }

        var email = user?.Email ?? $"missing-{Guid.NewGuid():N}@example.com";
        var result = await authService.ForgotPasswordAsync(new AccountIdentity { Email = email });
        Assert.True(result.ShouldSucceed().Accepted);
        Assert.Empty(result.Errors);
        if (user is not null)
        {
            var database = redis.GetDatabase();
            Assert.False(await database.KeyExistsAsync($"auth:password-reset:user:{user.Id}"));
        }
    }

    [Fact]
    public async Task reset_password_with_token_updates_persisted_hash()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var user = await CreateUserAsync(services);
        var context = services.GetRequiredService<AuthDbContext>();
        var authService = services.GetRequiredService<IAuthService>();
        var store = services.GetRequiredService<IPasswordResetStore>();
        var token = Guid.NewGuid().ToString("N");
        await store.StoreAsync(user.Id, user.Email, token, "123456", TimeSpan.FromMinutes(10));

        (await authService.ResetPasswordAsync(new PasswordReset
        {
            Token = token,
            NewPassword = "new-password"
        })).ShouldSucceed();

        context.ChangeTracker.Clear();
        var saved = await context.Users.SingleAsync(entry => entry.Id == user.Id);
        Assert.True(PasswordHasher.Verify("new-password", saved.PasswordHash));
        Assert.Null(await store.ConsumeByTokenAsync(token));
    }

    [Fact]
    public async Task reset_password_ends_every_session_of_that_account_only()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var (user, other) = (await CreateUserAsync(services), await CreateUserAsync(services));
        var context = services.GetRequiredService<AuthDbContext>();
        foreach (var account in new[] { user, other })
            account.PasswordHash = PasswordHasher.Hash("old-password");
        await context.SaveChangesAsync();
        var authService = services.GetRequiredService<IAuthService>();
        async Task<string> SignInAsync(string username, string password) => (await authService.LoginAsync(
            new LoginCredential { Username = username, Password = password })).ShouldSucceed().RefreshToken;
        var (phone, laptop) = (await SignInAsync(user.Username, "old-password"), await SignInAsync(user.Username, "old-password"));
        var unrelated = await SignInAsync(other.Username, "old-password");
        var token = Guid.NewGuid().ToString("N");
        await services.GetRequiredService<IPasswordResetStore>()
            .StoreAsync(user.Id, user.Email, token, "123456", TimeSpan.FromMinutes(10));

        (await authService.ResetPasswordAsync(new PasswordReset { Token = token, NewPassword = "new-password" })).ShouldSucceed();

        foreach (var session in new[] { phone, laptop })
        {
            var refused = await authService.RefreshAsync(new TokenRefresh { RefreshToken = session });
            Assert.Equal("inactive_refresh_token", Assert.Single(refused.Errors).Code);
        }
        (await authService.RefreshAsync(new TokenRefresh { RefreshToken = unrelated })).ShouldSucceed();
        var signedInAgain = await SignInAsync(user.Username, "new-password");
        (await authService.RefreshAsync(new TokenRefresh { RefreshToken = signedInAgain })).ShouldSucceed();
    }

    [Fact]
    public async Task reset_password_with_email_code_updates_persisted_hash()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var user = await CreateUserAsync(services);
        var context = services.GetRequiredService<AuthDbContext>();
        var authService = services.GetRequiredService<IAuthService>();
        var store = services.GetRequiredService<IPasswordResetStore>();
        await store.StoreAsync(user.Id, user.Email, Guid.NewGuid().ToString("N"), "123456", TimeSpan.FromMinutes(10));

        (await authService.ResetPasswordAsync(new PasswordReset
        {
            Email = user.Email.ToUpperInvariant(),
            Code = "123456",
            NewPassword = "new-password"
        })).ShouldSucceed();

        context.ChangeTracker.Clear();
        var saved = await context.Users.SingleAsync(entry => entry.Id == user.Id);
        Assert.True(PasswordHasher.Verify("new-password", saved.PasswordHash));
        Assert.Null(await store.ConsumeByCodeAsync(user.Email, "123456"));
    }

    [Fact]
    public async Task reset_password_rejects_short_password_before_consuming_request()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var user = await CreateUserAsync(services);
        var authService = services.GetRequiredService<IAuthService>();
        var store = services.GetRequiredService<IPasswordResetStore>();
        var token = Guid.NewGuid().ToString("N");
        await store.StoreAsync(user.Id, user.Email, token, "123456", TimeSpan.FromMinutes(10));

        var result = await authService.ResetPasswordAsync(new PasswordReset
        {
            Token = token,
            NewPassword = "short"
        });
        result.ShouldFail("Password must contain at least 8 characters");
        Assert.Equal(user.Id, await store.ConsumeByTokenAsync(token));
    }

    [Fact]
    public async Task reset_password_rejects_invalid_or_expired_request()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var user = await CreateUserAsync(services);
        var context = services.GetRequiredService<AuthDbContext>();
        var authService = services.GetRequiredService<IAuthService>();

        var result = await authService.ResetPasswordAsync(new PasswordReset
        {
            Token = "expired-token",
            NewPassword = "new-password"
        });
        result.ShouldFail("Reset token or code is invalid or expired");
        context.ChangeTracker.Clear();
        var saved = await context.Users.SingleAsync(entry => entry.Id == user.Id);
        Assert.True(PasswordHasher.Verify("old-password", saved.PasswordHash));
    }

    [Fact]
    public async Task reset_password_code_is_invalidated_after_five_wrong_guesses()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var user = await CreateUserAsync(services);
        var context = services.GetRequiredService<AuthDbContext>();
        var authService = services.GetRequiredService<IAuthService>();
        var store = services.GetRequiredService<IPasswordResetStore>();
        var token = Guid.NewGuid().ToString("N");
        await store.StoreAsync(
            user.Id,
            user.Email,
            token,
            "123456",
            TimeSpan.FromMinutes(10));

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var result = await authService.ResetPasswordAsync(new PasswordReset
            {
                Email = user.Email,
                Code = $"{attempt + 1:D6}",
                NewPassword = "new-password"
            });
            result.ShouldFail("Reset token or code is invalid or expired");
        }

        (await authService.ResetPasswordAsync(new PasswordReset
        {
            Email = user.Email,
            Code = "123456",
            NewPassword = "new-password"
        })).ShouldFail("Reset token or code is invalid or expired");
        Assert.Null(await store.ConsumeByTokenAsync(token));

        context.ChangeTracker.Clear();
        var saved = await context.Users.SingleAsync(entry => entry.Id == user.Id);
        Assert.True(PasswordHasher.Verify("old-password", saved.PasswordHash));
    }

    [Fact]
    public async Task reset_password_rejects_request_when_user_no_longer_exists()
    {
        using var scope = host.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var user = await CreateUserAsync(services);
        var context = services.GetRequiredService<AuthDbContext>();
        var authService = services.GetRequiredService<IAuthService>();
        var store = services.GetRequiredService<IPasswordResetStore>();
        var token = Guid.NewGuid().ToString("N");
        await store.StoreAsync(user.Id, user.Email, token, "123456", TimeSpan.FromMinutes(10));
        context.Users.Remove(user);
        await context.SaveChangesAsync();

        var result = await authService.ResetPasswordAsync(new PasswordReset
        {
            Token = token,
            NewPassword = "new-password"
        });
        result.ShouldFail("Reset token or code is invalid or expired");

        Assert.False(await context.Users.AnyAsync(entry => entry.Id == user.Id));
    }

    private static async Task<UserEntity> CreateUserAsync(IServiceProvider services)
    {
        var id = Guid.NewGuid().ToString("N")[..12];
        var user = new UserEntity
        {
            Email = $"reset-{id}@example.com",
            Username = $"reset_{id}",
            DisplayName = "Võ Tuấn Kiệt",
            PasswordHash = PasswordHasher.Hash("old-password"),
            IsActive = true
        };
        var context = services.GetRequiredService<AuthDbContext>();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }
}
