using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Grpc.Core;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

/// <summary>Access tokens as Auth issues them, for a person with exactly the given rights.</summary>
internal static class TestAccessToken
{
    public const long UserId = 42;
    public const string FullAccess = "grant_all_permissions";

    /// <param name="permissions">Comma-separated "module:mask" values, or <see cref="FullAccess"/>.</param>
    public static string Create(string permissions = "", long userId = UserId)
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(TestSecurityConfiguration.JwtPrivateKey);
        var claims = permissions.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(value => value == FullAccess ? new Claim(FullAccess, "true") : new Claim("perm", value))
            .Append(new Claim(ClaimTypes.NameIdentifier, userId.ToString()));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "app-auth", "app-services", claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256)));
    }

    public static Metadata Headers(string permissions = "", long userId = UserId) =>
        new() { { "authorization", $"Bearer {Create(permissions, userId)}" } };
}
