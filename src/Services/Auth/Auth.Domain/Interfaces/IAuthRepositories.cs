using Contracts.Interfaces;
using Auth.Domain.Entities;

namespace Auth.Domain.Interfaces;

public interface IUserRepository : IRepository<UserEntity>
{
    Task<UserEntity?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<UserEntity?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<bool> IsEmailTakenAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> IsUsernameTakenAsync(string username, CancellationToken cancellationToken = default);
}

public interface IUserFollowRepository : IRepository<UserFollowEntity>
{
}

public interface IRefreshTokenRepository : IRepository<RefreshTokenEntity>
{
    Task<RefreshTokenEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task RevokeAsync(RefreshTokenEntity token, string? ipAddress, string? replacedByHash);
}

public interface IRolePermissionRepository : IRepository<RolePermissionEntity>
{
    Task<Dictionary<string, long>> GetPermissionMaskByUserIdAsync(long userId, CancellationToken cancellationToken = default);
    Task<Dictionary<long, long>> GetPermissionMaskByRoleIdAsync(long roleId, CancellationToken cancellationToken = default);
}
