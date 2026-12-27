using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using Auth.Application.Interfaces;
using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

[Collection("api")]
public class auth_test(host_auth host)
{
    private static string ShortUid() => Guid.NewGuid().ToString("N")[..8];
    private static string UniqueEmail() => $"t_{ShortUid()}@x.com";
    private static string UniqueUsername() => $"u_{ShortUid()}";
    private const string Password = "Password123!";
    private const string IpAddress = "127.0.0.1";

    private static Registration CreateRegisterRequest(
        string email,
        string username,
        string displayName,
        string password) => new()
        {
            Email = email,
            Username = username,
            DisplayName = displayName,
            Password = password
        };

    private static LoginCredential CreateLoginRequest(
        string username,
        string password,
        string ipAddress) => new()
        {
            Username = username,
            Password = password,
            IpAddress = ipAddress
        };

    private static TokenRefresh CreateRefreshTokenRequest(
        string refreshToken,
        string ipAddress) => new()
        {
            RefreshToken = refreshToken,
            IpAddress = ipAddress
        };

    private static Session CreateLogoutRequest(string refreshToken) => new()
    {
        RefreshToken = refreshToken
    };

    // ===================== RegisterAsync =====================

    [Fact]
    public async Task register_user_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        var displayName = "Test UserEntity";
        var result = (await service.RegisterAsync(
            CreateRegisterRequest(email, username, displayName, Password))).ShouldSucceed();

        Assert.NotNull(result);
        Assert.NotEqual(0L, result.UserId);
        Assert.Equal(email, result.Email);
        Assert.Equal(username, result.Username);

        // Verify user was persisted in database correctly
        var savedUser = await uow.Users.GetByIdAsync(result.UserId);
        Assert.NotNull(savedUser);
        Assert.Equal(email, savedUser.Email);
        Assert.Equal(username, savedUser.Username);
        Assert.Equal(displayName, savedUser.DisplayName);
        Assert.True(savedUser.IsActive);
        Assert.NotEqual(default, savedUser.CreatedAt);
        Assert.NotEqual(default, savedUser.UpdatedAt);
        Assert.Null(savedUser.DeletedAt);
    }

    [Fact]
    public async Task register_user_email_taken()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var email = UniqueEmail();
        var result = (await service.RegisterAsync(
            CreateRegisterRequest(email, UniqueUsername(), "UserEntity", Password))).ShouldSucceed();

        // Verify first user exists in DB
        var savedUser = await uow.Users.GetByIdAsync(result.UserId);
        Assert.NotNull(savedUser);
        Assert.Equal(email, savedUser.Email);

        var failedResult = await service.RegisterAsync(
            CreateRegisterRequest(email, UniqueUsername(), "Other", Password));
        failedResult.ShouldFail("Email already taken");

        // Verify only ONE user has this email
        var emailCount = uow.Users.Query().Count(u => u.Email == email);
        Assert.Equal(1, emailCount);
    }

    [Fact]
    public async Task register_user_username_taken()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var username = UniqueUsername();
        var result = (await service.RegisterAsync(
            CreateRegisterRequest(UniqueEmail(), username, "UserEntity", Password))).ShouldSucceed();

        // Verify first user exists in DB
        var savedUser = await uow.Users.GetByIdAsync(result.UserId);
        Assert.NotNull(savedUser);
        Assert.Equal(username, savedUser.Username);

        var failedResult = await service.RegisterAsync(
            CreateRegisterRequest(UniqueEmail(), username, "Other", Password));
        failedResult.ShouldFail("Username already taken");

        // Verify only ONE user has this username
        var usernameCount = uow.Users.Query().Count(u => u.Username == username);
        Assert.Equal(1, usernameCount);
    }

    // ===================== LoginAsync =====================

    [Fact]
    public async Task login_user_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        var registeredUser = (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "Login UserEntity", Password))).ShouldSucceed();

        var result = (await service.LoginAsync(
            CreateLoginRequest(username, Password, IpAddress))).ShouldSucceed();

        Assert.NotNull(result);
        Assert.NotEmpty(result.AccessToken);
        Assert.NotEmpty(result.RefreshToken);
        Assert.True(result.ExpiresIn > 0);

        var currentUser = CreateCurrentUser(scope.ServiceProvider, result.AccessToken);
        Assert.True(currentUser.IsAuthenticated);
        Assert.Equal(registeredUser.UserId, currentUser.UserId);
        Assert.Equal(username, currentUser.Username);
        Assert.Equal(email, currentUser.Email);
        Assert.Empty(currentUser.Permissions);
        Assert.False(currentUser.GrantAllPermissions);
        Assert.True(currentUser.Principal.Identity?.IsAuthenticated);
    }

    private static ICurrentUser CreateCurrentUser(IServiceProvider services, string accessToken)
    {
        var rsa = services.GetRequiredService<RSA>();
        var jwtOptions = services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var principal = new JwtSecurityTokenHandler().ValidateToken(
            accessToken,
            new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new RsaSecurityKey(rsa),
                ValidateIssuer = true,
                ValidIssuer = jwtOptions.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtOptions.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            },
            out _);

        var httpContextAccessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };

        return new CurrentUser(httpContextAccessor);
    }

    [Fact]
    public async Task login_invalid_username()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var result = await service.LoginAsync(
            CreateLoginRequest("nonexistent-user", Password, IpAddress));
        result.ShouldFail("Invalid credentials");
    }

    [Fact]
    public async Task login_wrong_password()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "UserEntity", Password))).ShouldSucceed();

        var result = await service.LoginAsync(
            CreateLoginRequest(username, "WrongPassword!", IpAddress));
        result.ShouldFail("Invalid credentials");
    }

    [Fact]
    public async Task login_disabled_account()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "Disabled UserEntity", Password))).ShouldSucceed();

        // Disable account via unit of work
        var user = await uow.Users.GetByEmailAsync(email);
        Assert.NotNull(user);
        user.IsActive = false;
        await uow.Users.UpdateAsync(user);
        await uow.SaveChangesAsync();

        var result = await service.LoginAsync(
            CreateLoginRequest(username, Password, IpAddress));
        result.ShouldFail("Account is disabled");
    }

    // ===================== RefreshAsync =====================

    [Fact]
    public async Task refresh_token_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "Refresh UserEntity", Password))).ShouldSucceed();
        var loginResult = (await service.LoginAsync(
            CreateLoginRequest(username, Password, IpAddress))).ShouldSucceed();

        var result = (await service.RefreshAsync(
            CreateRefreshTokenRequest(loginResult.RefreshToken, IpAddress))).ShouldSucceed();

        Assert.NotNull(result);
        Assert.NotEmpty(result.AccessToken);
        Assert.NotEmpty(result.RefreshToken);
        Assert.True(result.ExpiresIn > 0);
        // Old token should be different from new token
        Assert.NotEqual(loginResult.RefreshToken, result.RefreshToken);
    }

    [Fact]
    public async Task refresh_invalid_token()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var result = await service.RefreshAsync(
            CreateRefreshTokenRequest("AABBCCDD00112233445566778899AABBCCDD00112233445566778899AABBCCDD0011", IpAddress));
        result.ShouldFail("Invalid refresh token");
    }

    [Fact]
    public async Task refresh_revoked_token()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "Refresh Revoked", Password))).ShouldSucceed();
        var loginResult = (await service.LoginAsync(
            CreateLoginRequest(username, Password, IpAddress))).ShouldSucceed();

        // First refresh revokes the original token
        (await service.RefreshAsync(
            CreateRefreshTokenRequest(loginResult.RefreshToken, IpAddress))).ShouldSucceed();

        // Using the old (now revoked) token should fail
        var failedResult = await service.RefreshAsync(
            CreateRefreshTokenRequest(loginResult.RefreshToken, IpAddress));
        failedResult.ShouldFail("Refresh token is expired or revoked");
    }

    [Fact]
    public async Task refresh_token_deleted_user()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "Deleted UserEntity", Password))).ShouldSucceed();
        var loginResult = (await service.LoginAsync(
            CreateLoginRequest(username, Password, IpAddress))).ShouldSucceed();

        // Soft-delete the user via unit of work
        var user = await uow.Users.GetByEmailAsync(email);
        Assert.NotNull(user);
        user.DeletedAt = DateTime.UtcNow;
        await uow.Users.UpdateAsync(user);
        await uow.SaveChangesAsync();

        // Refresh should still work (token is valid, user being missing gets empty username)
        var result = (await service.RefreshAsync(
            CreateRefreshTokenRequest(loginResult.RefreshToken, IpAddress))).ShouldSucceed();

        Assert.NotNull(result);
        Assert.NotEmpty(result.AccessToken);
        Assert.NotEmpty(result.RefreshToken);
        Assert.True(result.ExpiresIn > 0);
    }

    // ===================== LogoutAsync =====================

    [Fact]
    public async Task logout_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "Logout UserEntity", Password))).ShouldSucceed();
        var loginResult = (await service.LoginAsync(
            CreateLoginRequest(username, Password, IpAddress))).ShouldSucceed();

        (await service.LogoutAsync(
            CreateLogoutRequest(loginResult.RefreshToken))).ShouldSucceed();

        // Verify token is revoked by attempting to use it
        var failedResult = await service.RefreshAsync(
            CreateRefreshTokenRequest(loginResult.RefreshToken, IpAddress));
        failedResult.ShouldFail("Refresh token is expired or revoked");
    }

    [Fact]
    public async Task logout_invalid_token()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        (await service.LogoutAsync(
            CreateLogoutRequest("AABBCCDD00112233445566778899AABBCCDD00112233445566778899AABBCCDD0011"))).ShouldSucceed();
    }

    [Fact]
    public async Task logout_already_revoked_token()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var email = UniqueEmail();
        var username = UniqueUsername();
        (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "Logout Revoked", Password))).ShouldSucceed();
        var loginResult = (await service.LoginAsync(
            CreateLoginRequest(username, Password, IpAddress))).ShouldSucceed();

        // First logout revokes the token
        (await service.LogoutAsync(
            CreateLogoutRequest(loginResult.RefreshToken))).ShouldSucceed();

        // Second logout with the same (already revoked) token should not throw
        (await service.LogoutAsync(
            CreateLogoutRequest(loginResult.RefreshToken))).ShouldSucceed();
    }

}


