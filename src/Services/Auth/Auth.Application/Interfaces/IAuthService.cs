using Contracts.Protos.Auth;
using Contracts.Results;

namespace Auth.Application.Interfaces;

public interface IAuthService
{
    Task<ServiceResult<AuthToken>> LoginAsync(
        LoginCredential request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<AuthToken>> LoginWithGoogleAsync(
        GoogleCredential request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<LoginOtpChallenge>> RequestLoginOtpAsync(
        LoginOtpTarget request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<RegisteredUser>> RegisterAsync(
        Registration request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<AuthToken>> RefreshAsync(
        TokenRefresh request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<LogoutResult>> LogoutAsync(
        Session request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<ForgotChallenge>> ForgotPasswordAsync(
        AccountIdentity request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<PasswordResetChallenge>> ResetPasswordAsync(
        PasswordReset request,
        CancellationToken cancellationToken = default);
}
