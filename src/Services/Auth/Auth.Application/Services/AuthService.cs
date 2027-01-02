using System.Security.Cryptography;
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

public class AuthService(
    IAuthUnitOfWork uow,
    IJwtService jwtService,
    IMailEventPublisher mailEventPublisher,
    IPasswordResetStore passwordResetStore,
    ILoginOtpStore loginOtpStore,
    IConfiguration configuration,
    IMediaGrpcClientService mediaClient) : IAuthService
{
    public async Task<ServiceResult<AuthToken>> LoginAsync(
        LoginCredential request,
        CancellationToken cancellationToken = default)
    {
        var mode = string.IsNullOrWhiteSpace(request.Mode) ? "password" : request.Mode.ToLowerInvariant();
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
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Invalid credentials", "invalid_credentials"));

        if (!user.IsActive || user.DeletedAt != null)
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Account is disabled", "account_disabled"));

        if (mode == "password" && !PasswordHasher.Verify(request.Password, user.PasswordHash))
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Invalid credentials", "invalid_credentials"));
        if (mode == "otp" && (request.Code.Length != 6 || !request.Code.All(char.IsAsciiDigit) ||
            !await loginOtpStore.ConsumeAsync(user.Id, request.Code, cancellationToken)))
            return ServiceResult<AuthToken>.Failure(
                ServiceError.Unauthorized("Invalid credentials", "invalid_credentials"));

        user.LastLoginAt = DateTime.UtcNow;

        var permissions = await uow.RolePermissions.GetPermissionMaskByUserIdAsync(user.Id, cancellationToken);
        var hasGrantAll = await uow.RolePermissions.HasFullAccessAsync(user.Id, cancellationToken);
        var roleNames = await GetRoleNamesAsync(user.Id, cancellationToken);
        var accessToken = jwtService.GenerateAccessToken(
            user.Id, user.Username, user.Email, permissions, hasGrantAll, user.DisplayName, roleNames);

        var refreshTokenStr = TokenGenerator.GenerateRefreshToken();
        var refreshToken = new RefreshTokenEntity
        {
            UserId = user.Id,
            TokenHash = TokenGenerator.HashToken(refreshTokenStr),
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = request.IpAddress
        };
        await uow.RefreshTokens.AddAsync(refreshToken, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);

        return ServiceResult<AuthToken>.Success(new AuthToken
        {
            AccessToken = accessToken,
            RefreshToken = refreshTokenStr,
            ExpiresIn = 900
        });
    }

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

        var registrationSetting = await uow.Settings.GetByKeyAsync(
            SettingKeys.RegistrationEnabled,
            cancellationToken);
        if (registrationSetting != null &&
            bool.TryParse(registrationSetting.Value, out var registrationEnabled) &&
            !registrationEnabled)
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

        // Create new refresh token
        var newToken = new RefreshTokenEntity
        {
            UserId = storedToken.UserId,
            TokenHash = newRefreshTokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = request.IpAddress
        };
        await uow.RefreshTokens.AddAsync(newToken, cancellationToken);

        // Get user permissions for new access token
        var permissions = await uow.RolePermissions.GetPermissionMaskByUserIdAsync(user.Id, cancellationToken);
        var hasGrantAll = await uow.RolePermissions.HasFullAccessAsync(user.Id, cancellationToken);
        var roleNames = await GetRoleNamesAsync(user.Id, cancellationToken);
        var accessToken = jwtService.GenerateAccessToken(
            user.Id, user.Username, user.Email, permissions, hasGrantAll, user.DisplayName, roleNames);

        await uow.SaveChangesAsync(cancellationToken);

        return ServiceResult<AuthToken>.Success(new AuthToken
        {
            AccessToken = accessToken,
            RefreshToken = newRefreshTokenStr,
            ExpiresIn = 900
        });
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

    private async Task<List<string>> GetRoleNamesAsync(long userId, CancellationToken cancellationToken) =>
        await uow.Users.Query().AsNoTracking()
            .Where(user => user.Id == userId)
            .SelectMany(user => user.UserRoles)
            .Where(userRole => userRole.Role.IsActive && userRole.Role.DeletedAt == null)
            .Select(userRole => userRole.Role.Name)
            .Distinct()
            .ToListAsync(cancellationToken);
}
