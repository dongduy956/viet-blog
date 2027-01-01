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
    /// <summary>Ends every session of the account once the changes are saved.</summary>
    Task RevokeAllAsync(long userId, CancellationToken cancellationToken = default);
}

public interface IRolePermissionRepository : IRepository<RolePermissionEntity>
{
    /// <summary>Whether an active role gives the person every permission.</summary>
    Task<bool> HasFullAccessAsync(long userId, CancellationToken cancellationToken = default);
    Task<Dictionary<string, long>> GetPermissionMaskByUserIdAsync(long userId, CancellationToken cancellationToken = default);
    /// <summary>Those of the roles that give a permission the person does not have.</summary>
    Task<HashSet<long>> GetRolesBeyondAsync(long userId, IReadOnlyCollection<long> roleIds, CancellationToken cancellationToken = default);
    Task<Dictionary<long, long>> GetPermissionMaskByRoleIdAsync(long roleId, CancellationToken cancellationToken = default);
}
