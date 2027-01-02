using System.Security.Claims;
using System.Security.Cryptography;
using Auth.Infrastructure.Services;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

public sealed class google_token_test
{
    private const string ClientId = "site.apps.googleusercontent.com";
    private static readonly RsaSecurityKey Key = new(RSA.Create(2048));

    [Theory]
    [InlineData("https://accounts.google.com", ClientId, true, 5, true)]
    [InlineData("accounts.google.com", ClientId, true, 5, true)]
    [InlineData("https://evil.test", ClientId, true, 5, false)]
    [InlineData("https://accounts.google.com", "another-site", true, 5, false)]
    [InlineData("https://accounts.google.com", ClientId, false, 5, false)]
    [InlineData("https://accounts.google.com", ClientId, true, -5, false)]
    public async Task only_a_current_google_token_for_this_site_is_accepted(
        string issuer, string audience, bool confirmed, int minutes, bool accepted) =>
        Assert.Equal(accepted, await ReadAsync(Create(issuer, audience, confirmed, minutes, Key)) != null);

    [Fact]
    public async Task a_token_signed_by_somebody_else_is_refused() =>
        Assert.Null(await ReadAsync(Create("accounts.google.com", ClientId, true, 5, new RsaSecurityKey(RSA.Create(2048)))));

    private static async Task<object?> ReadAsync(string token)
    {
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, GoogleTokenVerifier.Parameters(ClientId, [Key]));
        return result.IsValid ? GoogleTokenVerifier.ToIdentity((JsonWebToken)result.SecurityToken) : null;
    }

    private static string Create(string issuer, string audience, bool confirmed, int minutes, RsaSecurityKey key) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddMinutes(-30),
            IssuedAt = DateTime.UtcNow.AddMinutes(-30),
            Expires = DateTime.UtcNow.AddMinutes(minutes),
            Subject = new ClaimsIdentity([
                new Claim("sub", "123"), new Claim("email", "Reader@Gmail.com"),
                new Claim("email_verified", confirmed ? "true" : "false", ClaimValueTypes.Boolean)
            ]),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256)
        });
}
