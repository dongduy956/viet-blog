using System.Security.Cryptography;

namespace Tests;

internal static class TestSecurityConfiguration
{
    private static readonly Lazy<(string PrivateKey, string PublicKey)> JwtKeys = new(() =>
    {
        using var rsa = RSA.Create(2048);
        return (rsa.ExportPkcs8PrivateKeyPem(), rsa.ExportSubjectPublicKeyInfoPem());
    });

    public static string JwtPrivateKey => JwtKeys.Value.PrivateKey;
    public static string JwtPublicKey => JwtKeys.Value.PublicKey;
    public static string MediaUploadServiceKey { get; } =
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    public static string ExportServiceKey { get; } =
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    public static string TelegramBotToken { get; } =
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
