using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Services;
using Contracts.Configurations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

[Collection("api")]
public class jwt_service_test(host_auth host)
{
    [Fact]
    public void generate_access_token_creates_signed_token_with_expected_claims()
    {
        using var scope = host.Host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IJwtService>();
        var rsa = scope.ServiceProvider.GetRequiredService<RSA>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<JwtOptions>>().Value;
        var issuedAt = DateTime.UtcNow;

        var accessToken = service.GenerateAccessToken(
            42,
            "alice",
            "alice@example.com",
            new Dictionary<string, long>
            {
                ["posts"] = 7,
                ["users"] = 3
            },
            grantAllPermissions: true);

        var (token, principal) = ValidateToken(accessToken, rsa, options);

        Assert.Equal(options.Issuer, token.Issuer);
        Assert.Contains(options.Audience, token.Audiences);
        Assert.Equal(SecurityAlgorithms.RsaSha256, token.Header.Alg);
        Assert.InRange(token.ValidTo, issuedAt.AddMinutes(14), issuedAt.AddMinutes(16));
        Assert.Equal("42", principal.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("alice", principal.FindFirstValue(ClaimTypes.Name));
        Assert.Equal("alice@example.com", principal.FindFirstValue(ClaimTypes.Email));
        Assert.Equal("true", principal.FindFirstValue("grant_all_permissions"));
        Assert.False(string.IsNullOrEmpty(principal.FindFirstValue(JwtRegisteredClaimNames.Jti)));
        Assert.Equal(
            ["posts:7", "users:3"],
            principal.FindAll("perm").Select(claim => claim.Value).OrderBy(value => value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void generate_access_token_omits_optional_claims_when_not_provided(string? email)
    {
        using var scope = host.Host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IJwtService>();
        var rsa = scope.ServiceProvider.GetRequiredService<RSA>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<JwtOptions>>().Value;

        var accessToken = service.GenerateAccessToken(42, "alice", email, [], grantAllPermissions: false);

        var (_, principal) = ValidateToken(accessToken, rsa, options);

        Assert.Null(principal.FindFirst(ClaimTypes.Email));
        Assert.Null(principal.FindFirst("grant_all_permissions"));
        Assert.Empty(principal.FindAll("perm"));
    }

    [Fact]
    public void generate_access_token_creates_unique_jti_for_each_token()
    {
        using var scope = host.Host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IJwtService>();
        var rsa = scope.ServiceProvider.GetRequiredService<RSA>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<JwtOptions>>().Value;

        var firstToken = service.GenerateAccessToken(42, "alice", null, []);
        var secondToken = service.GenerateAccessToken(42, "alice", null, []);

        var (_, firstPrincipal) = ValidateToken(firstToken, rsa, options);
        var (_, secondPrincipal) = ValidateToken(secondToken, rsa, options);

        Assert.NotEqual(
            firstPrincipal.FindFirstValue(JwtRegisteredClaimNames.Jti),
            secondPrincipal.FindFirstValue(JwtRegisteredClaimNames.Jti));
    }

    [Fact]
    public void validate_access_token_returns_identity_and_permissions()
    {
        using var scope = host.Host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IJwtService>();
        var accessToken = service.GenerateAccessToken(
            42,
            "alice",
            "alice@example.com",
            new Dictionary<string, long> { ["posts"] = 5 },
            grantAllPermissions: false);

        var result = service.ValidateAccessToken(accessToken);

        Assert.True(result.IsValid);
        Assert.Equal(42, result.UserId);
        Assert.Equal("alice", result.Username);
        Assert.Equal(["posts:5"], result.PermissionClaims);
        Assert.False(result.GrantAllPermissions);
    }

    [Fact]
    public void validate_access_token_rejects_a_token_signed_by_another_key()
    {
        using var scope = host.Host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IJwtService>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<JwtOptions>>();
        using var untrustedRsa = RSA.Create(2048);
        var untrustedService = new JwtService(untrustedRsa, options);
        var accessToken = untrustedService.GenerateAccessToken(42, "alice", null, []);

        var result = service.ValidateAccessToken(accessToken);

        Assert.False(result.IsValid);
        Assert.Equal(0, result.UserId);
        Assert.Empty(result.PermissionClaims);
    }

    private static (JwtSecurityToken Token, ClaimsPrincipal Principal) ValidateToken(
        string accessToken,
        RSA rsa,
        JwtOptions options)
    {
        var handler = new JwtSecurityTokenHandler();
        var principal = handler.ValidateToken(
            accessToken,
            new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new RsaSecurityKey(rsa.ExportParameters(false)),
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ValidateIssuer = true,
                ValidIssuer = options.Issuer,
                ValidateAudience = true,
                ValidAudience = options.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            },
            out var validatedToken);

        return (Assert.IsType<JwtSecurityToken>(validatedToken), principal);
    }
}
