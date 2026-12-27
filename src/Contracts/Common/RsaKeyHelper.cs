using System.Security.Cryptography;

namespace Contracts.Common;

public static class RsaKeyHelper
{
    public static RSA CreateFromPrivateKey(string privateKeyPem)
    {
        if (string.IsNullOrWhiteSpace(privateKeyPem))
            throw new InvalidOperationException("Jwt:PrivateKey must be provided by deployment configuration.");

        var rsa = RSA.Create();
        rsa.ImportFromPem(privateKeyPem);
        return rsa;
    }

    public static RSA CreateFromPublicKey(string publicKeyPem)
    {
        if (string.IsNullOrWhiteSpace(publicKeyPem))
            throw new InvalidOperationException("Jwt:PublicKey must be provided by deployment configuration.");

        var rsa = RSA.Create();
        rsa.ImportFromPem(publicKeyPem);
        return rsa;
    }

    public static (string PrivateKey, string PublicKey) GenerateKeyPair()
    {
        using var rsa = RSA.Create(4096);
        var privateKey = rsa.ExportRSAPrivateKeyPem();
        var publicKey = rsa.ExportRSAPublicKeyPem();
        return (privateKey, publicKey);
    }
}
