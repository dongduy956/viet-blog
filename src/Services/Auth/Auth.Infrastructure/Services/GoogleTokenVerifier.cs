using Auth.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Infrastructure.Services;

public sealed class GoogleTokenVerifier(
    IConfiguration configuration,
    ILogger<GoogleTokenVerifier> logger) : IGoogleTokenVerifier
{
    private readonly ConfigurationManager<OpenIdConnectConfiguration> keys = new(
        "https://accounts.google.com/.well-known/openid-configuration",
        new OpenIdConnectConfigurationRetriever(),
        new HttpDocumentRetriever { RequireHttps = true });

    public string ClientId { get; } = configuration["Google:ClientId"]?.Trim() ?? string.Empty;

    public async Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken = default)
    {
        if (ClientId.Length == 0 || string.IsNullOrWhiteSpace(idToken)) return null;
        var result = await ValidateAsync(idToken, await keys.GetConfigurationAsync(cancellationToken));
        if (result.Exception is SecurityTokenSignatureKeyNotFoundException)
        {
            // Google changes its keys every few days.
            keys.RequestRefresh();
            result = await ValidateAsync(idToken, await keys.GetConfigurationAsync(cancellationToken));
        }
        if (!result.IsValid)
        {
            logger.LogInformation(result.Exception, "A Google token was refused");
            return null;
        }
        return ToIdentity((JsonWebToken)result.SecurityToken);
    }

    private Task<TokenValidationResult> ValidateAsync(string idToken, OpenIdConnectConfiguration google) =>
        new JsonWebTokenHandler().ValidateTokenAsync(idToken, Parameters(ClientId, google.SigningKeys));

    internal static TokenValidationParameters Parameters(string clientId, IEnumerable<SecurityKey> signingKeys) => new()
    {
        ValidIssuers = ["https://accounts.google.com", "accounts.google.com"],
        ValidAudience = clientId,
        IssuerSigningKeys = signingKeys,
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        ValidateIssuerSigningKey = true,
        RequireExpirationTime = true,
        RequireSignedTokens = true,
        ClockSkew = TimeSpan.FromMinutes(1)
    };

    internal static GoogleIdentity? ToIdentity(JsonWebToken token)
    {
        token.TryGetPayloadValue("email", out string? email);
        token.TryGetPayloadValue("name", out string? name);
        var confirmed = token.TryGetPayloadValue("email_verified", out object? value) &&
            string.Equals(value?.ToString(), "true", StringComparison.OrdinalIgnoreCase);
        return confirmed && !string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(token.Subject)
            ? new GoogleIdentity(token.Subject, email.Trim().ToLowerInvariant(), name?.Trim() ?? string.Empty)
            : null;
    }
}
