using System.Security.Cryptography;
using System.Text;
using Auth.Domain.Interfaces;
using StackExchange.Redis;

namespace Auth.Infrastructure.Services;

public sealed class RedisOneTimeTokenStore(IConnectionMultiplexer redis) : IOneTimeTokenStore
{
    public async Task<string> CreateAsync(
        string purpose, string value, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await redis.GetDatabase().StringSetAsync(Key(purpose, token), value, lifetime);
        return token;
    }

    public async Task<string?> ReadAsync(string purpose, string token, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await redis.GetDatabase().StringGetAsync(Key(purpose, token));
    }

    public async Task<string?> ConsumeAsync(string purpose, string token, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await redis.GetDatabase().StringGetDeleteAsync(Key(purpose, token));
    }

    private static RedisKey Key(string purpose, string token) =>
        $"auth:{purpose}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)))}";
}
