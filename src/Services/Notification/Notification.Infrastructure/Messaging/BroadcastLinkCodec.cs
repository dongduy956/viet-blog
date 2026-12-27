using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using HashidsNet;

namespace Notification.Infrastructure.Messaging;

// Hashids gives the delivery a short URL-safe name. The signature protects public
// feedback and personalized redirects from links composed with a different ID.
public sealed class BroadcastLinkCodec(string signingKey)
{
    private readonly Hashids hashids = new("VietBlog.BroadcastDelivery", 8);
    private readonly byte[] key = Encoding.UTF8.GetBytes(signingKey);

    public string Encode(long deliveryId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(deliveryId);
        if (key.Length == 0) throw new InvalidOperationException("Missing broadcast link signing key.");
        var hash = hashids.EncodeLong(deliveryId);
        return $"{hash}.{Sign(hash)}";
    }

    public bool TryDecode(string code, out long deliveryId)
    {
        deliveryId = 0;
        if (key.Length == 0 || code.Length > 64) return false;
        var separator = code.IndexOf('.');
        if (separator < 1 || code.Length - separator - 1 != 22) return false;
        var hash = code[..separator];
        var signature = code[(separator + 1)..];
        return CryptographicOperations.FixedTimeEquals(
                   Encoding.ASCII.GetBytes(Sign(hash)), Encoding.ASCII.GetBytes(signature))
               && hashids.TryDecodeSingleLong(hash, out deliveryId) && deliveryId > 0;
    }

    private string Sign(string hash) =>
        Base64Url.EncodeToString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(hash)).AsSpan(0, 16));
}
