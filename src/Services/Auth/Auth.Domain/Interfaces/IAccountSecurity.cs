using Auth.Domain.Entities;
using Contracts.Interfaces;

namespace Auth.Domain.Interfaces;

public interface ITwoFactorRepository : IRepository<TwoFactorEntity>
{
    /// <summary>False when a code of this time step, or of a later one, was accepted before.</summary>
    Task<bool> UseStepAsync(long userId, long step, CancellationToken cancellationToken = default);
    /// <summary>False when the account has no such recovery code left.</summary>
    Task<bool> UseRecoveryCodeAsync(long userId, string codeHash, CancellationToken cancellationToken = default);
}

public interface IExternalLoginRepository : IRepository<ExternalLoginEntity>;

public interface IAuditLogRepository : IRepository<AuditLogEntity>;

/// <summary>Counts attempts in a time window that starts with the first one.</summary>
public interface IAttemptLimiter
{
    /// <summary>Counts one attempt. False when the limit was reached before.</summary>
    Task<bool> TryTakeAsync(string key, int limit, TimeSpan window, CancellationToken cancellationToken = default);
    Task ResetAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>Secrets that are sent to a person and come back once. Only their hash is stored.</summary>
public interface IOneTimeTokenStore
{
    Task<string> CreateAsync(string purpose, string value, TimeSpan lifetime, CancellationToken cancellationToken = default);
    Task<string?> ReadAsync(string purpose, string token, CancellationToken cancellationToken = default);
    Task<string?> ConsumeAsync(string purpose, string token, CancellationToken cancellationToken = default);
}

public sealed record GoogleIdentity(string Subject, string Email, string Name);

public interface IGoogleTokenVerifier
{
    /// <summary>Empty when sign-in with Google is not set up.</summary>
    string ClientId { get; }
    /// <summary>Null when Google did not issue the token for this website, or did not confirm the e-mail address.</summary>
    Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken cancellationToken = default);
}

/// <summary>What other services know about the person who is calling.</summary>
public interface IAccountDataCleaner
{
    /// <summary>Throws when a service did not answer. Calling it again is safe.</summary>
    Task ForgetCallerAsync(CancellationToken cancellationToken = default);
}
