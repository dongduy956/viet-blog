using System.Security.Cryptography;
using System.Text;
using Auth.Domain.Interfaces;
using StackExchange.Redis;

namespace Auth.Infrastructure.Services;

public sealed class RedisPasswordResetStore(IConnectionMultiplexer redis) : IPasswordResetStore
{
    private const string Prefix = "auth:password-reset";
    private const int MaxCodeAttempts = 5;

    public async Task StoreAsync(long userId, string email, string token, string code, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var database = redis.GetDatabase();
        var tokenHash = HashText(token);
        var emailKey = EmailKey(HashText(email.Trim().ToLowerInvariant()));
        var codeHash = HashText(code.Trim());
        var userKey = UserKey(userId);

        var previousUserValue = await database.StringGetAsync(userKey);
        if (previousUserValue.HasValue)
        {
            var previousTokenHash = previousUserValue.ToString();
            if (TryParseUserValue(previousUserValue, out var parsedTokenHash, out var previousEmailKey))
            {
                previousTokenHash = parsedTokenHash;
                await database.KeyDeleteAsync([TokenKey(previousTokenHash), previousEmailKey]);
            }
            else
            {
                var previousTokenValue = await database.StringGetDeleteAsync(TokenKey(previousTokenHash));
                if (TryParseTokenValue(previousTokenValue, out _, out var previousCodeKey))
                    await database.KeyDeleteAsync(previousCodeKey);
            }
        }

        var transaction = database.CreateTransaction();
        _ = transaction.StringSetAsync(TokenKey(tokenHash), $"{userId}|{emailKey}", lifetime);
        _ = transaction.StringSetAsync(
            emailKey,
            $"{userId}|{tokenHash}|{codeHash}|{MaxCodeAttempts}",
            lifetime);
        _ = transaction.StringSetAsync(userKey, $"{tokenHash}|{emailKey}", lifetime);
        if (!await transaction.ExecuteAsync())
            throw new InvalidOperationException("Unable to store the password reset request.");
    }

    public Task<long?> ConsumeByTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ConsumeAsync(redis.GetDatabase(), HashText(token));
    }

    public async Task<long?> ConsumeByCodeAsync(string email, string code, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var database = redis.GetDatabase();
        var emailKey = (RedisKey)EmailKey(HashText(email.Trim().ToLowerInvariant()));
        var submittedCodeHash = HashText(code.Trim());

        for (var retry = 0; retry < 10; retry++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stored = await database.StringGetAsync(emailKey);
            if (!TryParseEmailValue(
                    stored,
                    out var userId,
                    out var tokenHash,
                    out var expectedCodeHash,
                    out var attempts))
            {
                return null;
            }

            var tokenKey = (RedisKey)TokenKey(tokenHash);
            var expectedTokenValue = $"{userId}|{emailKey}";
            var expectedUserValue = $"{tokenHash}|{emailKey}";
            var lifetime = await database.KeyTimeToLiveAsync(emailKey);
            if (lifetime is null || lifetime <= TimeSpan.Zero)
                return null;

            var matches = HashesMatch(expectedCodeHash, submittedCodeHash);
            var transaction = database.CreateTransaction();
            transaction.AddCondition(Condition.StringEqual(emailKey, stored));
            transaction.AddCondition(Condition.StringEqual(tokenKey, expectedTokenValue));
            transaction.AddCondition(Condition.StringEqual(UserKey(userId), expectedUserValue));

            if (matches || attempts == 1)
            {
                _ = transaction.KeyDeleteAsync([emailKey, tokenKey, UserKey(userId)]);
            }
            else
            {
                _ = transaction.StringSetAsync(
                    emailKey,
                    $"{userId}|{tokenHash}|{expectedCodeHash}|{attempts - 1}",
                    lifetime.Value);
            }

            if (await transaction.ExecuteAsync())
                return matches ? userId : null;
        }

        return null;
    }

    private static async Task<long?> ConsumeAsync(IDatabase database, string tokenHash)
    {
        var tokenKey = (RedisKey)TokenKey(tokenHash);

        for (var retry = 0; retry < 10; retry++)
        {
            var tokenValue = await database.StringGetAsync(tokenKey);
            if (!TryParseTokenValue(tokenValue, out var userId, out var emailKey))
                return null;

            var expectedUserValue = $"{tokenHash}|{emailKey}";
            var transaction = database.CreateTransaction();
            transaction.AddCondition(Condition.StringEqual(tokenKey, tokenValue));
            transaction.AddCondition(Condition.StringEqual(UserKey(userId), expectedUserValue));
            _ = transaction.KeyDeleteAsync([tokenKey, emailKey, UserKey(userId)]);

            if (await transaction.ExecuteAsync())
                return userId;
        }

        return null;
    }

    private static bool TryParseTokenValue(RedisValue value, out long userId, out string emailKey)
    {
        userId = 0;
        emailKey = string.Empty;
        if (!value.HasValue)
            return false;

        var parts = value.ToString().Split('|', 2);
        return parts.Length == 2 &&
            long.TryParse(parts[0], out userId) &&
            !string.IsNullOrWhiteSpace(emailKey = parts[1]);
    }

    private static bool TryParseUserValue(
        RedisValue value,
        out string tokenHash,
        out string emailKey)
    {
        tokenHash = string.Empty;
        emailKey = string.Empty;
        if (!value.HasValue)
            return false;

        var parts = value.ToString().Split('|', 2);
        return parts.Length == 2 &&
            !string.IsNullOrWhiteSpace(tokenHash = parts[0]) &&
            !string.IsNullOrWhiteSpace(emailKey = parts[1]);
    }

    private static bool TryParseEmailValue(
        RedisValue value,
        out long userId,
        out string tokenHash,
        out string codeHash,
        out int attempts)
    {
        userId = 0;
        tokenHash = string.Empty;
        codeHash = string.Empty;
        attempts = 0;
        if (!value.HasValue)
            return false;

        var parts = value.ToString().Split('|', 4);
        return parts.Length == 4 &&
            long.TryParse(parts[0], out userId) &&
            !string.IsNullOrWhiteSpace(tokenHash = parts[1]) &&
            !string.IsNullOrWhiteSpace(codeHash = parts[2]) &&
            int.TryParse(parts[3], out attempts) &&
            attempts is > 0 and <= MaxCodeAttempts;
    }

    private static bool HashesMatch(string expected, string submitted)
    {
        try
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(expected),
                Convert.FromHexString(submitted));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string HashText(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string TokenKey(string tokenHash) => $"{Prefix}:token:{tokenHash}";
    private static string EmailKey(string emailHash) => $"{Prefix}:email:{emailHash}";
    private static string UserKey(long userId) => $"{Prefix}:user:{userId}";
}
