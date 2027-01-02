using Auth.Application.Interfaces;
using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Protos.Auth;
using Contracts.Results;
using Grpc.Core;

namespace Auth.Grpc.Services;

public class AuthGrpcServiceImpl : AuthGrpcService.AuthGrpcServiceBase
{
    private readonly IAuthService _authService;
    private readonly ISettingService _settingService;
    private readonly IJwtService _jwtService;
    private readonly ICurrentUser _currentUser;
    private readonly IAccountSecurityService _accountService;
    private readonly IAuditLogService _auditLogService;

    public AuthGrpcServiceImpl(
        IAuthService authService,
        ISettingService settingService,
        IJwtService jwtService,
        ICurrentUser currentUser,
        IAccountSecurityService accountService,
        IAuditLogService auditLogService)
    {
        _authService = authService;
        _settingService = settingService;
        _jwtService = jwtService;
        _currentUser = currentUser;
        _accountService = accountService;
        _auditLogService = auditLogService;
    }

    public override async Task<AuthToken> LoginWithGoogle(GoogleCredential request, ServerCallContext context) =>
        (await _authService.LoginWithGoogleAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<AccountActionResult> ConfirmEmail(EmailConfirmation request, ServerCallContext context) =>
        (await _accountService.ConfirmEmailAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<AccountActionResult> ResendEmailConfirmation(
        AccountActionRequest request, ServerCallContext context) =>
        (await _accountService.ResendEmailConfirmationAsync(_currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AuthToken> ChangePassword(PasswordChange request, ServerCallContext context) =>
        (await _accountService.ChangePasswordAsync(request, _currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AccountActionResult> DeleteAccount(PasswordProof request, ServerCallContext context) =>
        (await _accountService.DeleteAccountAsync(request, _currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<TwoFactorStatus> GetTwoFactor(AccountActionRequest request, ServerCallContext context) =>
        (await _accountService.GetTwoFactorAsync(_currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<TwoFactorSetup> BeginTwoFactor(PasswordProof request, ServerCallContext context) =>
        (await _accountService.BeginTwoFactorAsync(request, _currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<TwoFactorRecoveryCodes> EnableTwoFactor(TwoFactorCode request, ServerCallContext context) =>
        (await _accountService.EnableTwoFactorAsync(request, _currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AccountActionResult> DisableTwoFactor(PasswordProof request, ServerCallContext context) =>
        (await _accountService.DisableTwoFactorAsync(request, _currentUser.UserId, context.CancellationToken))
        .ToGrpcResponse(response => response);

    public override async Task<AuditLogCatalog> ListAuditLogs(AuditLogQuery request, ServerCallContext context) =>
        (await _auditLogService.ListAsync(request, context.CancellationToken)).ToGrpcResponse(response => response);

    public override async Task<AuthToken> Login(LoginCredential request, ServerCallContext context)
    {
        var result = await _authService.LoginAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<RegisteredUser> Register(Registration request, ServerCallContext context)
    {
        var result = await _authService.RegisterAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<AuthToken> RefreshToken(TokenRefresh request, ServerCallContext context)
    {
        var result = await _authService.RefreshAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<LogoutResult> Logout(Session request, ServerCallContext context)
    {
        var result = await _authService.LogoutAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<LoginOtpChallenge> RequestLoginOtp(LoginOtpTarget request, ServerCallContext context)
    {
        var result = await _authService.RequestLoginOtpAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<ForgotChallenge> ForgotPassword(AccountIdentity request, ServerCallContext context)
    {
        var result = await _authService.ForgotPasswordAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<PasswordResetChallenge> ResetPassword(PasswordReset request, ServerCallContext context)
    {
        var result = await _authService.ResetPasswordAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override Task<TokenValidation> ValidateToken(Token request, ServerCallContext context)
    {
        var result = _jwtService.ValidateAccessToken(request.AccessToken);
        var permissionRequested = !string.IsNullOrWhiteSpace(request.Module) || request.RequiredActionBit > 0;
        var hasRequiredPermission = !permissionRequested ||
            !string.IsNullOrWhiteSpace(request.Module) &&
            request.RequiredActionBit > 0 &&
            PermissionChecker.HasAnyPermission(
                result.PermissionClaims,
                request.Module,
                request.RequiredActionBit,
                result.GrantAllPermissions);

        var response = new TokenValidation
        {
            IsValid = result.IsValid && hasRequiredPermission,
            UserId = result.IsValid ? result.UserId : 0,
            Username = result.IsValid ? result.Username : string.Empty
        };
        if (result.IsValid) response.Permissions.AddRange(result.PermissionClaims);
        return Task.FromResult(response);
    }

    public override async Task<SettingCatalog> ListPublicSettings(
        SettingParams request,
        ServerCallContext context)
    {
        var result = await _settingService.ListPublicAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<SettingCatalog> GetSettings(
        SettingParams request,
        ServerCallContext context)
    {
        if (!_currentUser.HasPermission("settings:1"))
            return ServiceResult<SettingCatalog>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await _settingService.ListAsync(request, context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }

    public override async Task<UpdateSettingResult> UpdateSettings(
        SettingUpdate request,
        ServerCallContext context)
    {
        if (!_currentUser.HasPermission("settings:4"))
            return ServiceResult<UpdateSettingResult>
                .Failure(ServiceError.Forbidden())
                .ToGrpcResponse(response => response);

        var result = await _settingService.UpdateAsync(
            request,
            _currentUser.UserId,
            context.CancellationToken);
        return result.ToGrpcResponse(response => response);
    }
}

