using System.Security.Cryptography;

namespace Contracts.Common;

public static class TokenGenerator
{
    public static string GenerateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToHexString(bytes);
    }

    public static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Convert.FromHexString(token));
        return Convert.ToHexString(bytes);
    }
}
