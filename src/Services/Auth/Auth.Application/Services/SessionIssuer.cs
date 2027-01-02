using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Common;
using Contracts.Protos.Auth;
using Microsoft.EntityFrameworkCore;

namespace Auth.Application.Services;

/// <summary>Starts a session for a person whose identity has been checked.</summary>
public sealed class SessionIssuer(IAuthUnitOfWork uow, IJwtService jwtService)
{
    public async Task<AuthToken> StartAsync(
        UserEntity user, string ipAddress, CancellationToken cancellationToken = default)
    {
        user.LastLoginAt = DateTime.UtcNow;
        var refreshToken = TokenGenerator.GenerateRefreshToken();
        return await IssueAsync(user, refreshToken, ipAddress, cancellationToken);
    }

    /// <summary>Saves the changes that are waiting, together with the new refresh token.</summary>
    public async Task<AuthToken> IssueAsync(
        UserEntity user, string refreshToken, string ipAddress, CancellationToken cancellationToken = default)
    {
        await uow.RefreshTokens.AddAsync(new RefreshTokenEntity
        {
            UserId = user.Id,
            TokenHash = TokenGenerator.HashToken(refreshToken),
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = ipAddress
        }, cancellationToken);

        var permissions = await uow.RolePermissions.GetPermissionMaskByUserIdAsync(user.Id, cancellationToken);
        var hasGrantAll = await uow.RolePermissions.HasFullAccessAsync(user.Id, cancellationToken);
        var roleNames = await GetRoleNamesAsync(user.Id, cancellationToken);
        var accessToken = jwtService.GenerateAccessToken(
            user.Id, user.Username, user.Email, permissions, hasGrantAll, user.DisplayName, roleNames,
            user.IsEmailConfirmed);
        await uow.SaveChangesAsync(cancellationToken);
        return new AuthToken { AccessToken = accessToken, RefreshToken = refreshToken, ExpiresIn = 900 };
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
