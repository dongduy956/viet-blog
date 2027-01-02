using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Auth.Domain.Interfaces;
using Contracts.Configurations;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Infrastructure.Services;

public class JwtService(RSA rsaPrivateKey, IOptions<JwtOptions> jwtOptions) : IJwtService
{
    public string GenerateAccessToken(
        long userId,
        string username,
        string? email,
        Dictionary<string, long> permissionMasks,
        bool grantAllPermissions = false,
        string? displayName = null,
        IReadOnlyCollection<string>? roleNames = null,
        bool emailConfirmed = false)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, username),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (!string.IsNullOrWhiteSpace(email))
            claims.Add(new Claim(ClaimTypes.Email, email));
        if (emailConfirmed)
            claims.Add(new Claim("email_confirmed", "true"));
        if (!string.IsNullOrWhiteSpace(displayName))
            claims.Add(new Claim("display_name", displayName));
        if (roleNames != null)
            claims.AddRange(roleNames.Where(role => !string.IsNullOrWhiteSpace(role))
                .Distinct(StringComparer.Ordinal)
                .Select(role => new Claim(ClaimTypes.Role, role)));

        if (grantAllPermissions)
            claims.Add(new Claim("grant_all_permissions", "true"));

        foreach (var (module, mask) in permissionMasks)
        {
            claims.Add(new Claim("perm", $"{module}:{mask}"));
        }

        var key = new RsaSecurityKey(rsaPrivateKey);
        var creds = new SigningCredentials(key, SecurityAlgorithms.RsaSha256);

        var token = new JwtSecurityToken(
            issuer: jwtOptions.Value.Issuer,
            audience: jwtOptions.Value.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(15),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public JwtValidationResult ValidateAccessToken(string accessToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken)) return new JwtValidationResult(false);

        try
        {
            var principal = new JwtSecurityTokenHandler().ValidateToken(
                accessToken,
                new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new RsaSecurityKey(rsaPrivateKey),
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Value.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Value.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.Zero
                },
                out var validatedToken);

            if (validatedToken is not JwtSecurityToken jwt ||
                !string.Equals(jwt.Header.Alg, SecurityAlgorithms.RsaSha256, StringComparison.Ordinal))
            {
                return new JwtValidationResult(false);
            }

            if (!long.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) || userId <= 0)
                return new JwtValidationResult(false);

            return new JwtValidationResult(
                true,
                userId,
                principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty,
                principal.FindAll("perm").Select(claim => claim.Value).ToList(),
                principal.HasClaim(claim => claim.Type == "grant_all_permissions" && claim.Value == "true"));
        }
        catch (Exception exception) when (exception is SecurityTokenException or ArgumentException)
        {
            return new JwtValidationResult(false);
        }
    }
}
