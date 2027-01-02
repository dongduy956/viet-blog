using System.Security.Cryptography;
using System.Text;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Results;

namespace Auth.Application.Services;

/// <summary>Checks passwords and authenticator codes, and stops somebody who tries many of them.</summary>
public sealed class CredentialGuard(IAuthUnitOfWork uow, IAttemptLimiter attempts)
{
    public const string TooManyAttemptsCode = "too_many_attempts";
    private const int Limit = 10;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public static ServiceError TooManyAttempts { get; } = ServiceError.TooManyRequests(
        "Too many wrong attempts. Try again in 15 minutes or reset your password.", TooManyAttemptsCode);

    /// <summary>
    /// Null when the password is right. An unknown account is limited in the same way, so that the limit does not
    /// tell which accounts exist.
    /// </summary>
    public async Task<ServiceError?> CheckPasswordAsync(
        UserEntity? user, string identifier, string password, CancellationToken cancellationToken = default)
    {
        var key = user == null ? $"password:unknown:{Hash(identifier.ToLowerInvariant())}" : PasswordKey(user.Id);
        // Counted before the check, so that many requests at once do not get more attempts.
        if (!await attempts.TryTakeAsync(key, Limit, Window, cancellationToken)) return TooManyAttempts;
        if (user == null || !PasswordHasher.Verify(password, user.PasswordHash))
            return ServiceError.Unauthorized("Invalid credentials", "invalid_credentials");
        await attempts.ResetAsync(key, cancellationToken);
        return null;
    }

    public Task ForgetPasswordAttemptsAsync(long userId, CancellationToken cancellationToken = default) =>
        attempts.ResetAsync(PasswordKey(userId), cancellationToken);

    /// <summary>Accepts the code of the app, or one of the recovery codes. Each works once.</summary>
    public async Task<ServiceError?> CheckTwoFactorAsync(
        TwoFactorEntity twoFactor, string code, CancellationToken cancellationToken = default)
    {
        var key = $"two-factor:{twoFactor.UserId}";
        if (!await attempts.TryTakeAsync(key, Limit, Window, cancellationToken)) return TooManyAttempts;
        var normalized = code.Replace(" ", string.Empty).Replace("-", string.Empty).ToUpperInvariant();
        var accepted = Totp.FindStep(twoFactor.Secret, normalized, DateTime.UtcNow) is { } step
            ? await uow.TwoFactors.UseStepAsync(twoFactor.UserId, step, cancellationToken)
            : normalized.Length == RecoveryCodeLength &&
                await uow.TwoFactors.UseRecoveryCodeAsync(twoFactor.UserId, Hash(normalized), cancellationToken);
        if (!accepted) return ServiceError.Unauthorized("The code is wrong or was already used", "invalid_two_factor_code");
        await attempts.ResetAsync(key, cancellationToken);
        return null;
    }

    private const int RecoveryCodeLength = 10;

    public static (string[] Codes, List<string> Hashes) NewRecoveryCodes()
    {
        // Without letters and digits that look alike.
        var codes = Enumerable.Range(0, 10)
            .Select(_ => RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", RecoveryCodeLength)).ToArray();
        return (codes.Select(code => $"{code[..5]}-{code[5..]}").ToArray(), codes.Select(Hash).ToList());
    }

    private static string PasswordKey(long userId) => $"password:{userId}";
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
