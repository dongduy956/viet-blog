using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Auth.Application.Interfaces;
using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Events;
using Contracts.Protos.Auth;
using Contracts.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Auth.Application.Services;

public partial class AuthService(
    IAuthUnitOfWork uow,
    SessionIssuer sessions,
    CredentialGuard credentials,
    EmailConfirmationSender confirmations,
    IOneTimeTokenStore tokens,
    IGoogleTokenVerifier google,
    IMailEventPublisher mailEventPublisher,
    IPasswordResetStore passwordResetStore,
    ILoginOtpStore loginOtpStore,
    IConfiguration configuration,
    IMediaGrpcClientService mediaClient) : IAuthService
{
    private const string TwoFactorTicket = "two-factor-ticket";

    public async Task<ServiceResult<AuthToken>> LoginAsync(
        LoginCredential request,
        CancellationToken cancellationToken = default)
    {
        var mode = string.IsNullOrWhiteSpace(request.Mode) ? "password" : request.Mode.ToLowerInvariant();
        if (mode == "two_factor") return await FinishTwoFactorAsync(request, cancellationToken);
        if (mode != "password" && mode != "otp")
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Invalid credentials", "invalid_credentials"));

        var identifier = request.Username.Trim();
        if (identifier.Length == 0 || (mode == "password" && request.Password.Length == 0))
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Invalid credentials", "invalid_credentials"));

        var user = mode == "otp"
            ? await uow.Users.GetByEmailAsync(identifier, cancellationToken)
            : await uow.Users.GetByUsernameAsync(identifier, cancellationToken);
        if (user is null && mode == "password" && identifier.Contains('@'))
            user = await uow.Users.GetByEmailAsync(identifier, cancellationToken);
        if (user == null)
            return ServiceResult<AuthToken>.Failure(mode == "password"
                ? (await credentials.CheckPasswordAsync(null, identifier, request.Password, cancellationToken))!
                : ServiceError.Unauthorized("Invalid credentials", "invalid_credentials"));

        if (!user.IsActive || user.DeletedAt != null)
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Account is disabled", "account_disabled"));

        if (mode == "password" && await credentials.CheckPasswordAsync(
                user, identifier, request.Password, cancellationToken) is { } error)
            return ServiceResult<AuthToken>.Failure(error);
        if (mode == "otp" && (request.Code.Length != 6 || !request.Code.All(char.IsAsciiDigit) ||
            !await loginOtpStore.ConsumeAsync(user.Id, request.Code, cancellationToken)))
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Invalid credentials", "invalid_credentials"));

        return await CompleteAsync(user, request.IpAddress, cancellationToken);
    }

    /// <summary>Starts the session, or asks for the code of the authenticator app first.</summary>
    private async Task<ServiceResult<AuthToken>> CompleteAsync(
        UserEntity user, string ipAddress, CancellationToken cancellationToken)
    {
        if (await uow.TwoFactors.Query().AnyAsync(
                item => item.UserId == user.Id && item.EnabledAt != null, cancellationToken))
            return ServiceResult<AuthToken>.Success(new AuthToken
            {
                TwoFactorTicket = await tokens.CreateAsync(
                    TwoFactorTicket, user.Id.ToString(), TimeSpan.FromMinutes(5), cancellationToken)
            });
        return ServiceResult<AuthToken>.Success(await sessions.StartAsync(user, ipAddress, cancellationToken));
    }

    private async Task<ServiceResult<AuthToken>> FinishTwoFactorAsync(
        LoginCredential request, CancellationToken cancellationToken)
    {
        var expired = ServiceResult<AuthToken>.Failure(
            ServiceError.Unauthorized("The sign-in has expired. Start again.", "two_factor_ticket_expired"));
        // Consumed only after the right code, so that a typing mistake does not mean starting again.
        if (!long.TryParse(await tokens.ReadAsync(TwoFactorTicket, request.TwoFactorTicket, cancellationToken), out var userId))
            return expired;
        var user = await uow.Users.GetByIdAsync(userId, cancellationToken);
        var twoFactor = await uow.TwoFactors.Query().AsNoTracking().FirstOrDefaultAsync(
            item => item.UserId == userId && item.EnabledAt != null, cancellationToken);
        if (user is not { IsActive: true, DeletedAt: null } || twoFactor == null) return expired;
        if (await credentials.CheckTwoFactorAsync(twoFactor, request.Code, cancellationToken) is { } error)
            return ServiceResult<AuthToken>.Failure(error);
        if (await tokens.ConsumeAsync(TwoFactorTicket, request.TwoFactorTicket, cancellationToken) == null) return expired;
        return ServiceResult<AuthToken>.Success(await sessions.StartAsync(user, request.IpAddress, cancellationToken));
    }

    public async Task<ServiceResult<AuthToken>> LoginWithGoogleAsync(
        GoogleCredential request,
        CancellationToken cancellationToken = default)
    {
        if (await google.VerifyAsync(request.IdToken, cancellationToken) is not { } identity)
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Google did not confirm this account", "invalid_google_token"));

        var login = await uow.ExternalLogins.Query().AsNoTracking().FirstOrDefaultAsync(
            item => item.Provider == ExternalLoginEntity.Google && item.Subject == identity.Subject, cancellationToken);
        // Deleted accounts too: their address is still taken.
        var user = login != null
            ? await uow.Users.Query().IgnoreQueryFilters().FirstOrDefaultAsync(item => item.Id == login.UserId, cancellationToken)
            : await uow.Users.Query().IgnoreQueryFilters()
                .FirstOrDefaultAsync(item => item.Email.ToLower() == identity.Email, cancellationToken);
        if (user is { IsActive: false } or { DeletedAt: not null })
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Account is disabled", "account_disabled"));

        if (user == null)
        {
            if (await IsRegistrationClosedAsync(cancellationToken))
                return ServiceResult<AuthToken>.Failure(
                    ServiceError.Forbidden("Registration is currently disabled", "registration_disabled"));
            if (identity.Email.Length > 50)
                return ServiceResult<AuthToken>.Failure(
                    ServiceError.Validation("The e-mail address is too long", "email", "email_too_long"));
            user = await uow.Users.AddAsync(new UserEntity
            {
                Email = identity.Email,
                Username = await FreeUsernameAsync(identity.Email, cancellationToken),
                DisplayName = identity.Name.Length == 0
                    ? identity.Email.Split('@')[0]
                    : identity.Name[..Math.Min(identity.Name.Length, 150)],
                // Nobody knows it. The person can set one with "forgot password".
                PasswordHash = PasswordHasher.Hash(TokenGenerator.GenerateRefreshToken()),
                IsActive = true,
                IsEmailConfirmed = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
        }
        else if (login == null && !user.IsEmailConfirmed)
        {
            // Somebody else may have registered with this address and wait for its owner to come.
            user.PasswordHash = PasswordHasher.Hash(TokenGenerator.GenerateRefreshToken());
            user.IsEmailConfirmed = true;
            user.UpdatedAt = DateTime.UtcNow;
            await uow.RefreshTokens.RevokeAllAsync(user.Id, cancellationToken);
            await uow.TwoFactors.Query().Where(item => item.UserId == user.Id).ExecuteDeleteAsync(cancellationToken);
            await uow.ExternalLogins.Query().Where(item => item.UserId == user.Id).ExecuteDeleteAsync(cancellationToken);
        }

        if (login == null)
        {
            await uow.ExternalLogins.AddAsync(new ExternalLoginEntity
            {
                Provider = ExternalLoginEntity.Google,
                Subject = identity.Subject,
                UserId = user.Id,
                CreatedAt = DateTime.UtcNow
            }, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
        }
        return await CompleteAsync(user, request.IpAddress, cancellationToken);
    }

    private async Task<string> FreeUsernameAsync(string email, CancellationToken cancellationToken)
    {
        var name = NotInUsername().Replace(email.Split('@')[0], string.Empty);
        name = name.Length == 0 ? "reader" : name[..Math.Min(name.Length, 20)];
        var candidate = name;
        while (await uow.Users.Query().IgnoreQueryFilters().AnyAsync(user => user.Username == candidate, cancellationToken))
            candidate = $"{name}{RandomNumberGenerator.GetInt32(1_000, 10_000_000)}";
        return candidate;
    }

    [GeneratedRegex("[^a-z0-9._-]")]
    private static partial Regex NotInUsername();

    private async Task<bool> IsRegistrationClosedAsync(CancellationToken cancellationToken) =>
        bool.TryParse((await uow.Settings.GetByKeyAsync(SettingKeys.RegistrationEnabled, cancellationToken))?.Value,
            out var enabled) && !enabled;

    public async Task<ServiceResult<LoginOtpChallenge>> RequestLoginOtpAsync(
        LoginOtpTarget request,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await uow.Users.GetByEmailAsync(email, cancellationToken);

        if (user is null)
            return ServiceResult<LoginOtpChallenge>.Failure(
                ServiceError.NotFound("Email không tồn tại trong hệ thống.", "email_not_found"));

        if (!user.IsActive || user.DeletedAt != null)
            return ServiceResult<LoginOtpChallenge>.Failure(
                ServiceError.FailedPrecondition(
                    "Tài khoản chưa được kích hoạt hoặc đã bị khóa.", "account_inactive"));

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        await loginOtpStore.StoreAsync(user.Id, code, TimeSpan.FromMinutes(10), cancellationToken);
        await mailEventPublisher.PublishAsync(new MailEvent(
            Guid.NewGuid().ToString("N"), MailEventActions.LoginOtp, user.Email, user.DisplayName,
            DateTime.UtcNow, new LoginOtpMailData(code, DateTime.UtcNow.AddMinutes(10), 10)), cancellationToken);
        return ServiceResult<LoginOtpChallenge>.Success(new LoginOtpChallenge { Accepted = true });
    }

    public async Task<ServiceResult<RegisteredUser>> RegisterAsync(
        Registration request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            return ServiceResult<RegisteredUser>.Failure(
                ServiceError.Validation("Password must contain at least 8 characters", "password", "weak_password"));

        if (await IsRegistrationClosedAsync(cancellationToken))
        {
            return ServiceResult<RegisteredUser>.Failure(
                ServiceError.Forbidden("Registration is currently disabled", "registration_disabled"));
        }

        if (request.AvatarFileContent is { Length: > 0 } &&
            (request.AvatarFileContent.Length > 2 * 1024 * 1024 ||
             request.AvatarMimeType is not ("image/jpeg" or "image/png" or "image/webp") ||
             string.IsNullOrWhiteSpace(request.AvatarFileName)))
            return ServiceResult<RegisteredUser>.Failure(
                ServiceError.Validation("Invalid avatar image", "avatar", "invalid_avatar"));

        if (UserService.MissingSignInName(request.Email, request.Username) is { } missing)
            return ServiceResult<RegisteredUser>.Failure(missing);

        if (await uow.Users.IsEmailTakenAsync(request.Email, cancellationToken))
            return ServiceResult<RegisteredUser>.Failure(
                ServiceError.Conflict("Email already taken", "email_taken", "email"));

        if (await uow.Users.IsUsernameTakenAsync(request.Username, cancellationToken))
            return ServiceResult<RegisteredUser>.Failure(
                ServiceError.Conflict("Username already taken", "username_taken", "username"));

        var user = new UserEntity
        {
            Email = request.Email,
            Username = request.Username,
            DisplayName = request.DisplayName,
            PasswordHash = PasswordHasher.Hash(request.Password),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        user = await uow.Users.AddAsync(user, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);

        var avatarUploaded = false;
        if (request.AvatarFileContent is { Length: > 0 })
        {
            try
            {
                var upload = await mediaClient.UploadAvatarAsync(request.AvatarFileContent.ToByteArray(),
                    request.AvatarFileName, request.AvatarMimeType, user.Id, cancellationToken);
                if (upload is not null)
                {
                    user.AvatarMediaId = upload.FileId;
                    await uow.Users.UpdateAsync(user, cancellationToken);
                    await uow.SaveChangesAsync(cancellationToken);
                    avatarUploaded = true;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Registration has already persisted; report the failed optional avatar separately.
            }
        }

        await confirmations.TrySendAsync(user, cancellationToken);

        return ServiceResult<RegisteredUser>.Success(new RegisteredUser
        {
            UserId = user.Id,
            Email = user.Email,
            Username = user.Username,
            AvatarUploaded = avatarUploaded
        });
    }

    public async Task<ServiceResult<ForgotChallenge>> ForgotPasswordAsync(
        AccountIdentity request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await uow.Users.GetByEmailAsync(normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive || user.DeletedAt != null)
            return ServiceResult<ForgotChallenge>.Success(new ForgotChallenge { Accepted = true });

        var rawToken = TokenGenerator.GenerateRefreshToken();
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var expiresAt = DateTime.UtcNow.AddMinutes(10);
        await passwordResetStore.StoreAsync(
            user.Id,
            normalizedEmail,
            rawToken,
            code,
            TimeSpan.FromMinutes(10),
            cancellationToken);

        var resetBaseUrl = configuration["PasswordResetUrl"] ?? "http://localhost:3000/reset-password";
        var resetUrl = $"{resetBaseUrl}?token={Uri.EscapeDataString(rawToken)}&email={Uri.EscapeDataString(normalizedEmail)}";
        await mailEventPublisher.PublishAsync(new MailEvent(
            Guid.NewGuid().ToString("N"),
            MailEventActions.ResetPassword,
            user.Email,
            user.DisplayName,
            DateTime.UtcNow,
            new ResetPasswordMailData(code, resetUrl, expiresAt, 10)), cancellationToken);

        return ServiceResult<ForgotChallenge>.Success(new ForgotChallenge { Accepted = true });
    }

    public async Task<ServiceResult<PasswordResetChallenge>> ResetPasswordAsync(
        PasswordReset request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            return ServiceResult<PasswordResetChallenge>.Failure(
                ServiceError.Validation("Password must contain at least 8 characters", "newPassword", "weak_password"));

        long? userId = null;
        if (!string.IsNullOrWhiteSpace(request.Token))
            userId = await passwordResetStore.ConsumeByTokenAsync(request.Token, cancellationToken);
        else if (!string.IsNullOrWhiteSpace(request.Email) && !string.IsNullOrWhiteSpace(request.Code))
            userId = await passwordResetStore.ConsumeByCodeAsync(request.Email, request.Code, cancellationToken);

        if (userId is null)
            return ServiceResult<PasswordResetChallenge>.Failure(
                ServiceError.Unauthorized("Reset token or code is invalid or expired", "invalid_reset_token"));

        var user = await uow.Users.GetByIdAsync(userId.Value, cancellationToken);
        if (user == null)
            return ServiceResult<PasswordResetChallenge>.Failure(
                ServiceError.Unauthorized("Reset token or code is invalid or expired", "invalid_reset_token"));
        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        // Whoever knew the old password may still be signed in.
        await uow.RefreshTokens.RevokeAllAsync(user.Id, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        await credentials.ForgetPasswordAttemptsAsync(user.Id, cancellationToken);
        return ServiceResult<PasswordResetChallenge>.Success(new PasswordResetChallenge { Success = true });
    }

    public async Task<ServiceResult<AuthToken>> RefreshAsync(
        TokenRefresh request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = TokenGenerator.HashToken(request.RefreshToken);
        var storedToken = await uow.RefreshTokens.GetByTokenHashAsync(tokenHash, cancellationToken);
        if (storedToken == null)
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Invalid refresh token", "invalid_refresh_token"));

        if (!storedToken.IsActive)
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Refresh token is expired or revoked", "inactive_refresh_token"));

        // A session ends with the account; otherwise it could be renewed forever.
        var user = await uow.Users.GetByIdAsync(storedToken.UserId, cancellationToken);
        if (user is null || !user.IsActive || user.DeletedAt != null)
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Account is disabled", "account_disabled"));

        // Revoke old token
        var newRefreshTokenStr = TokenGenerator.GenerateRefreshToken();
        var newRefreshTokenHash = TokenGenerator.HashToken(newRefreshTokenStr);

        await uow.RefreshTokens.RevokeAsync(storedToken, request.IpAddress, newRefreshTokenHash);

        return ServiceResult<AuthToken>.Success(
            await sessions.IssueAsync(user, newRefreshTokenStr, request.IpAddress, cancellationToken));
    }

    public async Task<ServiceResult<LogoutResult>> LogoutAsync(
        Session request,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = TokenGenerator.HashToken(request.RefreshToken);
        var storedToken = await uow.RefreshTokens.GetByTokenHashAsync(tokenHash, cancellationToken);
        if (storedToken != null && storedToken.IsActive)
        {
            await uow.RefreshTokens.RevokeAsync(storedToken, null, null);
            await uow.SaveChangesAsync(cancellationToken);
        }
        return ServiceResult<LogoutResult>.Success(new LogoutResult { Success = true });
    }
}
