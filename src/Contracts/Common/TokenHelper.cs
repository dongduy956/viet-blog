using System.Security.Cryptography;

namespace Contracts.Common;

public static class TokenHelper
{
    public static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToHexString(bytes);
    }

    public static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Convert.FromHexString(token));
        return Convert.ToHexString(bytes);
    }
}
