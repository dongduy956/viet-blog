using System.Security.Cryptography;
using System.Text;
using Auth.Domain.Interfaces;
using StackExchange.Redis;

namespace Auth.Infrastructure.Services;

public sealed class RedisLoginOtpStore(IConnectionMultiplexer redis) : ILoginOtpStore
{
    public async Task StoreAsync(long userId, string code, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await redis.GetDatabase().StringSetAsync(Key(userId), $"{Hash(code)}|5", lifetime);
    }

    public async Task<bool> ConsumeAsync(long userId, string code, CancellationToken cancellationToken = default)
    {
        var database = redis.GetDatabase();
        var key = (RedisKey)Key(userId);
        var codeHash = Hash(code);

        for (var retry = 0; retry < 10; retry++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stored = await database.StringGetAsync(key);
            if (!stored.HasValue)
                return false;

            var parts = stored.ToString().Split('|', 2);
            if (parts.Length != 2 || !int.TryParse(parts[1], out var attempts) || attempts < 1)
                return false;

            var matches = parts[0] == codeHash;
            var transaction = database.CreateTransaction();
            transaction.AddCondition(Condition.StringEqual(key, stored));

            if (matches || attempts == 1)
            {
                _ = transaction.KeyDeleteAsync(key);
            }
            else
            {
                var lifetime = await database.KeyTimeToLiveAsync(key);
                if (lifetime is null || lifetime <= TimeSpan.Zero)
                    return false;
                _ = transaction.StringSetAsync(key, $"{parts[0]}|{attempts - 1}", lifetime.Value);
            }

            if (await transaction.ExecuteAsync())
                return matches;
        }

        return false;
    }

    private static string Key(long userId) => $"auth:login-otp:user:{userId}";
    private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
