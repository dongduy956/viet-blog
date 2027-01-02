using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Interfaces;
using Contracts.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Auth.Infrastructure.Persistence;

public class UserRepository(AuthDbContext context) : Repository<UserEntity>(context), IUserRepository
{
    public async Task<UserEntity?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        => await DbSet.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower(), cancellationToken);

    public async Task<UserEntity?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default)
        => await DbSet.FirstOrDefaultAsync(u => u.Username == username, cancellationToken);

    public async Task<bool> IsEmailTakenAsync(string email, CancellationToken cancellationToken = default)
        => await DbSet.AnyAsync(u => u.Email == email, cancellationToken);

    public async Task<bool> IsUsernameTakenAsync(string username, CancellationToken cancellationToken = default)
        => await DbSet.AnyAsync(u => u.Username == username, cancellationToken);
}

public sealed class ImportBatchReceiptRepository(AuthDbContext context) : IImportBatchReceiptRepository
{
    public Task<ImportBatchReceiptEntity?> FindAsync(
        long jobId,
        int batchIndex,
        string resourceType,
        CancellationToken cancellationToken = default) =>
        context.ImportBatchReceipts.AsNoTracking().SingleOrDefaultAsync(receipt =>
            receipt.JobId == jobId &&
            receipt.BatchIndex == batchIndex &&
            receipt.ResourceType == resourceType,
            cancellationToken);

    public async Task AddAsync(
        ImportBatchReceiptEntity receipt,
        CancellationToken cancellationToken = default) =>
        await context.ImportBatchReceipts.AddAsync(receipt, cancellationToken);
}

public class TwoFactorRepository(AuthDbContext context) : Repository<TwoFactorEntity>(context), ITwoFactorRepository
{
    public async Task<bool> UseStepAsync(long userId, long step, CancellationToken cancellationToken = default) =>
        await DbSet.Where(item => item.UserId == userId && item.LastUsedStep < step)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.LastUsedStep, step), cancellationToken) == 1;

    // One statement, so that two requests cannot both use the code.
    public async Task<bool> UseRecoveryCodeAsync(long userId, string codeHash, CancellationToken cancellationToken = default) =>
        await Context.Database.ExecuteSqlAsync(
            $"""
            UPDATE user_two_factor SET recovery_codes = array_remove(recovery_codes, {codeHash})
            WHERE user_id = {userId} AND {codeHash} = ANY(recovery_codes)
            """, cancellationToken) == 1;
}

public class ExternalLoginRepository(AuthDbContext context)
    : Repository<ExternalLoginEntity>(context), IExternalLoginRepository;

public class AuditLogRepository(AuthDbContext context) : Repository<AuditLogEntity>(context), IAuditLogRepository;

public class UserFollowRepository : Repository<UserFollowEntity>, IUserFollowRepository
{
    public UserFollowRepository(AuthDbContext context) : base(context) { }
}

public class RefreshTokenRepository(AuthDbContext context) : Repository<RefreshTokenEntity>(context), IRefreshTokenRepository
{
    public async Task<RefreshTokenEntity?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
        => await DbSet.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task RevokeAsync(RefreshTokenEntity token, string? ipAddress, string? replacedByHash)
    {
        token.RevokedAt = DateTime.UtcNow;
        token.RevokedByIp = ipAddress;
        token.ReplacedByTokenHash = replacedByHash;
    }

    public async Task RevokeAllAsync(long userId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var tokens = await DbSet.Where(token => token.UserId == userId && token.RevokedAt == null && token.ExpiresAt > now)
            .ToListAsync(cancellationToken);
        foreach (var token in tokens) token.RevokedAt = now;
    }
}

public class SettingRepository : Repository<SettingEntity>, ISettingRepository
{
    public SettingRepository(AuthDbContext context) : base(context) { }

    public override Task<List<SettingEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
        DbSet.AsNoTracking().OrderBy(setting => setting.Key).ToListAsync(cancellationToken);

    public Task<SettingEntity?> GetByKeyAsync(string key, CancellationToken cancellationToken = default) =>
        DbSet.FirstOrDefaultAsync(setting => setting.Key == key, cancellationToken);

    public Task<List<SettingEntity>> GetByKeysAsync(
        IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default) =>
        DbSet.Where(setting => keys.Contains(setting.Key)).ToListAsync(cancellationToken);
}

public class RolePermissionRepository(AuthDbContext context) : Repository<RolePermissionEntity>(context), IRolePermissionRepository
{
    public async Task<Dictionary<long, long>> GetPermissionMaskByRoleIdAsync(long roleId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsNoTracking()
            .Where(rp => rp.RoleId == roleId)
            .ToDictionaryAsync(rp => rp.ModuleId, rp => rp.PermissionMask, cancellationToken);
    }

    public Task<bool> HasFullAccessAsync(long userId, CancellationToken cancellationToken = default) =>
        Context.Set<UserEntity>()
            .AsNoTracking()
            .Where(u => u.Id == userId && u.DeletedAt == null)
            .SelectMany(u => u.UserRoles)
            .Select(ur => ur.Role)
            .Where(r => r.IsActive && r.DeletedAt == null)
            .AnyAsync(r => r.GrantAllPermissions, cancellationToken);

    public async Task<HashSet<long>> GetRolesBeyondAsync(
        long userId, IReadOnlyCollection<long> roleIds, CancellationToken cancellationToken = default)
    {
        if (roleIds.Count == 0 || await HasFullAccessAsync(userId, cancellationToken)) return [];
        var own = await GetPermissionMaskByUserIdAsync(userId, cancellationToken);
        var given = await DbSet.AsNoTracking()
            .Where(rp => roleIds.Contains(rp.RoleId) && rp.Module.IsActive && rp.Module.DeletedAt == null)
            .Select(rp => new { rp.RoleId, Module = rp.Module.Code, rp.PermissionMask })
            .ToListAsync(cancellationToken);
        return given.Where(permission => (permission.PermissionMask & ~own.GetValueOrDefault(permission.Module)) != 0)
            .Select(permission => permission.RoleId).ToHashSet();
    }

    public async Task<Dictionary<string, long>> GetPermissionMaskByUserIdAsync(long userId, CancellationToken cancellationToken = default)
    {
        if (await HasFullAccessAsync(userId, cancellationToken))
        {
            var actionEntries = await Context.Set<ModuleActionEntity>()
                .AsNoTracking()
                .Where(ma => ma.Module.IsActive && ma.Module.DeletedAt == null
                          && ma.Action.IsActive && ma.Action.DeletedAt == null)
                .Select(ma => new { Module = ma.Module.Code, ma.Action.BitValue })
                .ToListAsync(cancellationToken);

            return actionEntries
                .GroupBy(x => x.Module)
                .ToDictionary(
                    g => g.Key,
                    g => g.Aggregate(0L, (mask, entry) => mask | entry.BitValue));
        }

        var permissionEntries = await Context.Set<UserEntity>()
            .AsNoTracking()
            .Where(u => u.Id == userId && u.DeletedAt == null)
            .SelectMany(u => u.UserRoles)
            .Select(ur => ur.Role)
            .Where(r => r.IsActive && r.DeletedAt == null)
            .SelectMany(r => r.RolePermissions)
            .Where(rp => rp.Module.IsActive && rp.Module.DeletedAt == null)
            .Select(rp => new { Module = rp.Module.Code, rp.PermissionMask })
            .ToListAsync(cancellationToken);

        return permissionEntries
            .GroupBy(x => x.Module)
            .ToDictionary(
                g => g.Key,
                g => g.Aggregate(0L, (mask, entry) => mask | entry.PermissionMask));
    }
}

public class ModuleRepository(AuthDbContext context) : Repository<ModuleEntity>(context), IModuleRepository
{
    public async Task<List<ModuleEntity>> GetActiveOrderedAsync(CancellationToken cancellationToken = default)
        => await DbSet
            .AsNoTracking()
            .Where(m => m.IsActive && m.DeletedAt == null)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Id)
            .ToListAsync(cancellationToken);
}

public class ModuleActionRepository(AuthDbContext context) : Repository<ModuleActionEntity>(context), IModuleActionRepository
{
    public async Task<Dictionary<long, List<ModuleActionInfo>>> GetActiveGroupedByModuleAsync(CancellationToken cancellationToken = default)
        => await DbSet
            .AsNoTracking()
            .Where(ma => ma.Module.IsActive && ma.Module.DeletedAt == null
                      && ma.Action.IsActive && ma.Action.DeletedAt == null)
            .Select(ma => new ModuleActionInfo
            {
                ModuleId = ma.ModuleId,
                ActionCode = ma.Action.Code,
                ActionName = ma.Action.Name,
                ActionDescription = ma.Action.Description,
                ActionBitValue = ma.Action.BitValue
            })
            .GroupBy(ma => ma.ModuleId)
            .ToDictionaryAsync(g => g.Key, g => g.ToList(), cancellationToken);
}
