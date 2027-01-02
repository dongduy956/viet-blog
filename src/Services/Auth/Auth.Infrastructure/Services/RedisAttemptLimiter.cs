using Auth.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Auth.Infrastructure.Services;

public sealed class RedisAttemptLimiter(
    IConnectionMultiplexer redis,
    ILogger<RedisAttemptLimiter> logger) : IAttemptLimiter
{
    // In one step: a counter without an end would lock the account for good.
    private const string Count =
        """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 then redis.call('PEXPIRE', KEYS[1], ARGV[1]) end
        return count
        """;

    public async Task<bool> TryTakeAsync(
        string key, int limit, TimeSpan window, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var count = (long)await redis.GetDatabase().ScriptEvaluateAsync(
                Count, [Key(key)], [(long)window.TotalMilliseconds]);
            return count <= limit;
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            // Without Redis people can still sign in with their password.
            logger.LogWarning(exception, "Attempts are not counted because Redis does not answer");
            return true;
        }
    }

    public async Task ResetAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try { await redis.GetDatabase().KeyDeleteAsync(Key(key)); }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            logger.LogWarning(exception, "Attempts were not reset because Redis does not answer");
        }
    }

    private static RedisKey Key(string key) => $"auth:attempts:{key}";
}
