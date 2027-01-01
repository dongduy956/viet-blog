using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

internal static class TestSecurityConfiguration
{
    private static readonly Lazy<(string PrivateKey, string PublicKey)> JwtKeys = new(() =>
    {
        using var rsa = RSA.Create(2048);
        return (rsa.ExportPkcs8PrivateKeyPem(), rsa.ExportSubjectPublicKeyInfoPem());
    });

    // All hosts use the same key, and the library caches by key for the whole process. Without this, a host that stops disposes the
    // key another host is still using.
    [ModuleInitializer]
    internal static void KeepKeysOfHostsApart() => CryptoProviderFactory.Default.CacheSignatureProviders = false;

    public static string JwtPrivateKey => JwtKeys.Value.PrivateKey;
    public static string JwtPublicKey => JwtKeys.Value.PublicKey;
    public static string MediaUploadServiceKey { get; } =
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    public static string ExportServiceKey { get; } =
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    public static string TelegramBotToken { get; } =
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
