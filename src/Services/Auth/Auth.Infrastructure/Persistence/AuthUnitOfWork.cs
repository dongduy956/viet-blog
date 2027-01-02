using Contracts.Persistence;
using Contracts.Interfaces;
using Auth.Domain.Interfaces;
using Auth.Domain.Entities;

namespace Auth.Infrastructure.Persistence;

public class AuthUnitOfWork : UnitOfWork<AuthDbContext>, IAuthUnitOfWork
{
    public AuthUnitOfWork(
        AuthDbContext context,
        IUserRepository users,
        IRoleRepository roles,
        IRefreshTokenRepository refreshTokens,
        IRolePermissionRepository rolePermissions,
        IModuleRepository modules,
        IModuleActionRepository moduleActions,
        IUserFollowRepository userFollows,
        ISettingRepository settings,
        ITwoFactorRepository twoFactors,
        IExternalLoginRepository externalLogins,
        IAuditLogRepository auditLogs,
        IImportBatchReceiptRepository importBatchReceipts)
        : base(context)
    {
        Users = users;
        Roles = roles;
        RefreshTokens = refreshTokens;
        RolePermissions = rolePermissions;
        Modules = modules;
        ModuleActions = moduleActions;
        UserFollows = userFollows;
        Settings = settings;
        TwoFactors = twoFactors;
        ExternalLogins = externalLogins;
        AuditLogs = auditLogs;
        ImportBatchReceipts = importBatchReceipts;
    }

    public IUserRepository Users { get; }
    public IRoleRepository Roles { get; }
    public IRefreshTokenRepository RefreshTokens { get; }
    public IRolePermissionRepository RolePermissions { get; }
    public IModuleRepository Modules { get; }
    public IModuleActionRepository ModuleActions { get; }
    public IUserFollowRepository UserFollows { get; }
    public ISettingRepository Settings { get; }
    public ITwoFactorRepository TwoFactors { get; }
    public IExternalLoginRepository ExternalLogins { get; }
    public IAuditLogRepository AuditLogs { get; }
    public IImportBatchReceiptRepository ImportBatchReceipts { get; }
}
