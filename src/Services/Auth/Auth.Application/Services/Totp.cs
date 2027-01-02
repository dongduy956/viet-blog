using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Auth.Application.Services;

/// <summary>Codes of authenticator apps (RFC 6238): six digits, 30 seconds, SHA-1, which every app supports.</summary>
public static class Totp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;

    public static string NewSecret()
    {
        // 160 bits, which Base32 writes in 32 letters without padding.
        var bytes = RandomNumberGenerator.GetBytes(20);
        return string.Concat(bytes.Chunk(5).SelectMany(group =>
        {
            var bits = group.Aggregate(0L, (value, next) => value << 8 | next);
            return Enumerable.Range(0, 8).Select(index => Alphabet[(int)(bits >> (35 - index * 5) & 31)]);
        }));
    }

    public static string Uri(string secret, string issuer, string account) =>
        $"otpauth://totp/{System.Uri.EscapeDataString(issuer)}:{System.Uri.EscapeDataString(account)}" +
        $"?secret={secret}&issuer={System.Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits=6&period={StepSeconds}";

    public static long StepAt(DateTime utc) => (long)(utc - DateTime.UnixEpoch).TotalSeconds / StepSeconds;

    public static string CodeAt(string secret, long step)
    {
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(Decode(secret), counter);
        var offset = hash[^1] & 15;
        var number = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & int.MaxValue;
        return (number % 1_000_000).ToString("D6");
    }

    /// <summary>The time step the code belongs to. One step to each side is accepted, because phone clocks are not exact.</summary>
    public static long? FindStep(string secret, string code, DateTime utc)
    {
        var now = StepAt(utc);
        for (var step = now - 1; step <= now + 1; step++)
            if (CodeAt(secret, step) == code) return step;
        return null;
    }

    private static byte[] Decode(string secret)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var letter in secret)
        {
            buffer = (buffer << 5 | Alphabet.IndexOf(letter)) & 0xFFFF;
            bits += 5;
            if (bits < 8) continue;
            bits -= 8;
            bytes.Add((byte)(buffer >> bits));
        }
        return [.. bytes];
    }
}
