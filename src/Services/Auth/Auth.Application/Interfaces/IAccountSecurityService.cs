using Contracts.Protos.Auth;
using Contracts.Results;

namespace Auth.Application.Interfaces;

/// <summary>What people do with the security of their own account.</summary>
public interface IAccountSecurityService
{
    Task<ServiceResult<AccountActionResult>> ConfirmEmailAsync(
        EmailConfirmation request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AccountActionResult>> ResendEmailConfirmationAsync(
        long userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<AuthToken>> ChangePasswordAsync(
        PasswordChange request, long userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<AccountActionResult>> DeleteAccountAsync(
        PasswordProof request, long userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<TwoFactorStatus>> GetTwoFactorAsync(long userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<TwoFactorSetup>> BeginTwoFactorAsync(
        PasswordProof request, long userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<TwoFactorRecoveryCodes>> EnableTwoFactorAsync(
        TwoFactorCode request, long userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<AccountActionResult>> DisableTwoFactorAsync(
        PasswordProof request, long userId, CancellationToken cancellationToken = default);
}

public interface IAuditLogService
{
    Task<ServiceResult<AuditLogCatalog>> ListAsync(AuditLogQuery request, CancellationToken cancellationToken = default);
}
