using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Notification.Infrastructure.Messaging;

/// <summary>
/// Signed links for the newsletter. They carry the address themselves, so an address is stored only after its owner
/// has confirmed it, and a link in an old mail still works.
/// </summary>
public sealed class NewsletterLinks(string siteUrl, string signingKey)
{
    private const string Confirm = "confirm";
    private const string Unsubscribe = "unsubscribe";
    private static readonly TimeSpan ConfirmLifetime = TimeSpan.FromDays(7);
    private readonly string site = siteUrl.TrimEnd('/');
    private readonly byte[] key = HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingKey), "newsletter-links"u8);

    public string ConfirmUrl(string email) =>
        $"{site}/newsletter/confirm?token={Create(Confirm, email, DateTimeOffset.UtcNow.Add(ConfirmLifetime))}";

    public string UnsubscribeUrl(string email) => $"{site}/newsletter/unsubscribe?token={Create(Unsubscribe, email, null)}";

    /// <summary>For the button of the mail program, which sends a POST request without opening a page (RFC 8058).</summary>
    public string OneClickUnsubscribeUrl(string email) =>
        $"{site}/api/newsletter/unsubscribe?token={Create(Unsubscribe, email, null)}";

    public string? ReadConfirmation(string token) => Read(Confirm, token);
    public string? ReadUnsubscription(string token) => Read(Unsubscribe, token);

    private string Create(string purpose, string email, DateTimeOffset? expires)
    {
        var payload = Base64Url.EncodeToString(Encoding.UTF8.GetBytes($"{expires?.ToUnixTimeSeconds() ?? 0}|{email}"));
        return $"{payload}.{Sign(purpose, payload)}";
    }

    private string? Read(string purpose, string token)
    {
        var parts = token.Trim().Split('.');
        if (parts.Length != 2 || token.Length > 1_000 || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(Sign(purpose, parts[0])), Encoding.UTF8.GetBytes(parts[1]))) return null;
        var values = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(parts[0])).Split('|', 2);
        var expires = long.Parse(values[0]);
        return expires > 0 && DateTimeOffset.FromUnixTimeSeconds(expires) < DateTimeOffset.UtcNow ? null : values[1];
    }

    private string Sign(string purpose, string payload) =>
        Base64Url.EncodeToString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{purpose}|{payload}")));
}
