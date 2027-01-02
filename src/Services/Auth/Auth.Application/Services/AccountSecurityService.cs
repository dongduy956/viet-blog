using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Auth.Application.Services;

public sealed class AccountSecurityService(
    IAuthUnitOfWork uow,
    CredentialGuard credentials,
    SessionIssuer sessions,
    EmailConfirmationSender confirmations,
    IOneTimeTokenStore tokens,
    IAttemptLimiter attempts,
    IAccountDataCleaner otherServices,
    ILogger<AccountSecurityService> logger) : IAccountSecurityService
{
    private const string FallbackIssuer = "VietBlog";

    private static ServiceError WrongPassword { get; } =
        ServiceError.Validation("The current password is wrong", "currentPassword", "wrong_password");

    public async Task<ServiceResult<AccountActionResult>> ConfirmEmailAsync(
        EmailConfirmation request, CancellationToken cancellationToken = default)
    {
        var invalid = ServiceResult<AccountActionResult>.Failure(ServiceError.Validation(
            "The confirmation link is invalid or has expired", "token", "invalid_confirmation_token"));
        // Not consumed: mail programs open links in advance, and the person still has to see that it worked.
        var value = string.IsNullOrWhiteSpace(request.Token)
            ? null
            : await tokens.ReadAsync(EmailConfirmationSender.Purpose, request.Token.Trim(), cancellationToken);
        var parts = value?.Split('|', 2);
        if (parts is not { Length: 2 } || !long.TryParse(parts[0], out var userId)) return invalid;
        var user = await uow.Users.Query().FirstOrDefaultAsync(
            user => user.Id == userId && user.IsActive && user.Email == parts[1], cancellationToken);
        if (user == null) return invalid;
        if (!user.IsEmailConfirmed)
        {
            user.IsEmailConfirmed = true;
            user.UpdatedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(cancellationToken);
        }
        return Done();
    }

    public async Task<ServiceResult<AccountActionResult>> ResendEmailConfirmationAsync(
        long userId, CancellationToken cancellationToken = default)
    {
        if (await FindAsync(userId, cancellationToken) is not { } user) return Unknown<AccountActionResult>();
        if (user.IsEmailConfirmed) return Done();
        if (!await attempts.TryTakeAsync($"confirm-mail:{userId}", 3, TimeSpan.FromHours(1), cancellationToken))
            return ServiceResult<AccountActionResult>.Failure(ServiceError.TooManyRequests(
                "The confirmation mail was already sent a few times. Try again in an hour."));
        await confirmations.SendAsync(user, cancellationToken);
        return Done();
    }

    public async Task<ServiceResult<AuthToken>> ChangePasswordAsync(
        PasswordChange request, long userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Validation("Password must contain at least 8 characters", "newPassword", "weak_password"));
        if (await FindAsync(userId, cancellationToken) is not { } user) return Unknown<AuthToken>();
        if (await CheckOwnPasswordAsync(user, request.CurrentPassword, cancellationToken) is { } error)
            return ServiceResult<AuthToken>.Failure(error);

        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        // Every other device has to sign in again. This one goes on with the new session.
        await uow.RefreshTokens.RevokeAllAsync(userId, cancellationToken);
        return ServiceResult<AuthToken>.Success(
            await sessions.StartAsync(user, request.IpAddress, cancellationToken));
    }

    public async Task<ServiceResult<AccountActionResult>> DeleteAccountAsync(
        PasswordProof request, long userId, CancellationToken cancellationToken = default)
    {
        if (await FindAsync(userId, cancellationToken) is not { } user) return Unknown<AccountActionResult>();
        if (await CheckOwnPasswordAsync(user, request.Password, cancellationToken) is { } error)
            return ServiceResult<AccountActionResult>.Failure(error);
        if (await uow.RolePermissions.HasFullAccessAsync(userId, cancellationToken) &&
            !await uow.Users.Query().AnyAsync(other => other.Id != userId && other.IsActive &&
                other.UserRoles.Any(userRole => userRole.Role.GrantAllPermissions && userRole.Role.IsActive), cancellationToken))
            return ServiceResult<AccountActionResult>.Failure(ServiceError.FailedPrecondition(
                "The last administrator cannot delete this account", "last_administrator"));

        try
        {
            // First, while the account still exists: if a service does not answer, the person can try again.
            await otherServices.ForgetCallerAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Data of user {UserId} could not be removed from another service", userId);
            return ServiceResult<AccountActionResult>.Failure(new ServiceError(
                503, "account_cleanup_failed", "The account could not be deleted right now. Try again in a few minutes."));
        }

        await uow.BeginTransactionAsync(cancellationToken);
        try
        {
            await uow.RefreshTokens.RevokeAllAsync(userId, cancellationToken);
            await uow.TwoFactors.Query().Where(item => item.UserId == userId).ExecuteDeleteAsync(cancellationToken);
            await uow.ExternalLogins.Query().Where(item => item.UserId == userId).ExecuteDeleteAsync(cancellationToken);
            await uow.UserFollows.Query().Where(item => item.FollowerId == userId || item.FollowingId == userId)
                .ExecuteDeleteAsync(cancellationToken);
            await uow.Users.Query().Include(item => item.UserRoles).Where(item => item.Id == userId).LoadAsync(cancellationToken);
            user.UserRoles.Clear();
            // The row stays, because posts refer to their author. Nothing in it tells who it was.
            user.Email = $"deleted-{userId}@deleted.invalid";
            user.Username = $"deleted-{userId}";
            user.DisplayName = "Tài khoản đã xóa";
            user.PasswordHash = PasswordHasher.Hash(TokenGenerator.GenerateRefreshToken());
            user.AvatarMediaId = null;
            user.Bio = null;
            user.IsActive = false;
            user.IsEmailConfirmed = false;
            user.LastLoginAt = null;
            user.DeletedAt = user.UpdatedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(cancellationToken);
            await uow.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await uow.RollbackTransactionAsync(cancellationToken);
            throw;
        }
        return Done();
    }

    public async Task<ServiceResult<TwoFactorStatus>> GetTwoFactorAsync(
        long userId, CancellationToken cancellationToken = default)
    {
        var twoFactor = await uow.TwoFactors.Query().AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == userId && item.EnabledAt != null, cancellationToken);
        return ServiceResult<TwoFactorStatus>.Success(new TwoFactorStatus
        {
            Enabled = twoFactor != null,
            RecoveryCodesLeft = twoFactor?.RecoveryCodes.Count ?? 0
        });
    }

    public async Task<ServiceResult<TwoFactorSetup>> BeginTwoFactorAsync(
        PasswordProof request, long userId, CancellationToken cancellationToken = default)
    {
        if (await FindAsync(userId, cancellationToken) is not { } user) return Unknown<TwoFactorSetup>();
        // Otherwise somebody at an unlocked computer could lock the owner out.
        if (await CheckOwnPasswordAsync(user, request.Password, cancellationToken) is { } error)
            return ServiceResult<TwoFactorSetup>.Failure(error);
        var twoFactor = await uow.TwoFactors.Query().FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        if (twoFactor?.EnabledAt != null) return AlreadyEnabled<TwoFactorSetup>();
        if (twoFactor == null)
            await uow.TwoFactors.AddAsync(twoFactor = new TwoFactorEntity { UserId = userId }, cancellationToken);
        twoFactor.Secret = Totp.NewSecret();
        twoFactor.LastUsedStep = 0;
        twoFactor.CreatedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync(cancellationToken);
        var siteName = (await uow.Settings.GetByKeyAsync("site.name", cancellationToken))?.Value;
        return ServiceResult<TwoFactorSetup>.Success(new TwoFactorSetup
        {
            Secret = twoFactor.Secret,
            Uri = Totp.Uri(twoFactor.Secret, string.IsNullOrWhiteSpace(siteName) ? FallbackIssuer : siteName.Trim(), user.Email)
        });
    }

    public async Task<ServiceResult<TwoFactorRecoveryCodes>> EnableTwoFactorAsync(
        TwoFactorCode request, long userId, CancellationToken cancellationToken = default)
    {
        var twoFactor = await uow.TwoFactors.Query().FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        if (twoFactor == null)
            return ServiceResult<TwoFactorRecoveryCodes>.Failure(ServiceError.FailedPrecondition(
                "Start the set-up first", "two_factor_not_started"));
        if (twoFactor.EnabledAt != null) return AlreadyEnabled<TwoFactorRecoveryCodes>();
        // The code shows that the app has the secret.
        if (await credentials.CheckTwoFactorAsync(twoFactor, request.Code, cancellationToken) is { } error)
            return ServiceResult<TwoFactorRecoveryCodes>.Failure(
                error.StatusCode == 401 ? ServiceError.Validation(error.Message, "code", error.Code) : error);
        var (codes, hashes) = CredentialGuard.NewRecoveryCodes();
        twoFactor.EnabledAt = DateTime.UtcNow;
        twoFactor.RecoveryCodes = hashes;
        await uow.SaveChangesAsync(cancellationToken);
        var response = new TwoFactorRecoveryCodes();
        response.Codes.AddRange(codes);
        return ServiceResult<TwoFactorRecoveryCodes>.Success(response);
    }

    public async Task<ServiceResult<AccountActionResult>> DisableTwoFactorAsync(
        PasswordProof request, long userId, CancellationToken cancellationToken = default)
    {
        if (await FindAsync(userId, cancellationToken) is not { } user) return Unknown<AccountActionResult>();
        if (await CheckOwnPasswordAsync(user, request.Password, cancellationToken) is { } error)
            return ServiceResult<AccountActionResult>.Failure(error);
        await uow.TwoFactors.Query().Where(item => item.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        return Done();
    }

    private Task<UserEntity?> FindAsync(long userId, CancellationToken cancellationToken) =>
        uow.Users.Query().FirstOrDefaultAsync(user => user.Id == userId && user.IsActive, cancellationToken);

    /// <summary>A wrong password is no reason to sign the person out, which status 401 would do.</summary>
    private async Task<ServiceError?> CheckOwnPasswordAsync(
        UserEntity user, string password, CancellationToken cancellationToken)
    {
        var error = await credentials.CheckPasswordAsync(user, user.Username, password, cancellationToken);
        return error?.StatusCode == 401 ? WrongPassword : error;
    }

    private static ServiceResult<AccountActionResult> Done() =>
        ServiceResult<AccountActionResult>.Success(new AccountActionResult { Success = true });

    private static ServiceResult<T> Unknown<T>() =>
        ServiceResult<T>.Failure(ServiceError.Unauthorized("Account is disabled", "account_disabled"));

    private static ServiceResult<T> AlreadyEnabled<T>() => ServiceResult<T>.Failure(
        ServiceError.Conflict("Two-step sign-in is already on", "two_factor_already_enabled"));
}
