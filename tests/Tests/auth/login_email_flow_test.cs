using Auth.Application.Interfaces;
using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Protos.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("api")]
public class login_email_flow_test(host_auth host)
{
    private const string Password = "Password123!";
    private const string IpAddress = "127.0.0.1";

    private static Registration CreateRegisterRequest(
        string email,
        string username,
        string displayName) => new()
        {
            Email = email,
            Username = username,
            DisplayName = displayName,
            Password = Password
        };

    private static LoginCredential CreateLoginRequest(string username, string password) => new()
    {
        Username = username,
        Password = password,
        IpAddress = IpAddress
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task password_login_accepts_trimmed_username_or_case_insensitive_email(bool useEmail)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        var uniqueId = Guid.NewGuid().ToString("N")[..12];
        var username = $"email_login_{uniqueId}";
        var email = $"email-login-{uniqueId}@example.com";
        var registered = (await service.RegisterAsync(
            CreateRegisterRequest(email, username, "Email Login"))).ShouldSucceed();

        var identifier = useEmail ? email.ToUpperInvariant() : username;
        var result = (await service.LoginAsync(
            CreateLoginRequest($"  {identifier}  ", Password))).ShouldSucceed();
        var refreshToken = await uow.RefreshTokens.GetByTokenHashAsync(TokenGenerator.HashToken(result.RefreshToken));

        Assert.NotEmpty(result.AccessToken);
        Assert.NotNull(refreshToken);
        Assert.Equal(registered.UserId, refreshToken.UserId);
    }

    [Fact]
    public async Task password_login_preserves_exact_username_priority_over_email()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        var uniqueId = Guid.NewGuid().ToString("N")[..12];
        var identifier = $"id-{uniqueId}@example.com";
        var usernameOwner = (await service.RegisterAsync(CreateRegisterRequest(
            $"owner-{uniqueId}@example.com", identifier, "Username Owner"))).ShouldSucceed();
        (await service.RegisterAsync(
            CreateRegisterRequest(identifier, $"other_{uniqueId}", "Email Owner"))).ShouldSucceed();

        var result = (await service.LoginAsync(
            CreateLoginRequest(identifier, Password))).ShouldSucceed();
        var refreshToken = await uow.RefreshTokens.GetByTokenHashAsync(TokenGenerator.HashToken(result.RefreshToken));

        Assert.NotNull(refreshToken);
        Assert.Equal(usernameOwner.UserId, refreshToken.UserId);
    }

    [Theory]
    [InlineData("wrong_password")]
    [InlineData("disabled")]
    [InlineData("deleted")]
    public async Task email_login_retains_credential_and_account_checks(string failure)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var uow = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        var uniqueId = Guid.NewGuid().ToString("N")[..12];
        var email = $"blocked-email-{uniqueId}@example.com";
        var registered = (await service.RegisterAsync(
            CreateRegisterRequest(email, $"blocked_{uniqueId}", "Blocked User"))).ShouldSucceed();
        var user = await uow.Users.GetByIdAsync(registered.UserId);
        Assert.NotNull(user);
        if (failure == "disabled")
            user.IsActive = false;
        if (failure == "deleted")
            user.DeletedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync();

        var password = failure == "wrong_password" ? "WrongPassword!" : Password;
        var result = await service.LoginAsync(CreateLoginRequest(email, password));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task password_login_rejects_unknown_email()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IAuthService>();

        var result = await service.LoginAsync(
            CreateLoginRequest($"missing-{Guid.NewGuid():N}@example.com", Password));
        result.ShouldFail("Invalid credentials");
    }
}
