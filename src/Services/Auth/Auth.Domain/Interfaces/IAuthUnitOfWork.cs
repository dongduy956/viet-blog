using Contracts.Interfaces;

namespace Auth.Domain.Interfaces;

public interface IAuthUnitOfWork : IUnitOfWork
{
    IUserRepository Users { get; }
    IRoleRepository Roles { get; }
    IRefreshTokenRepository RefreshTokens { get; }
    IRolePermissionRepository RolePermissions { get; }
    IModuleRepository Modules { get; }
    IModuleActionRepository ModuleActions { get; }
    IUserFollowRepository UserFollows { get; }
    ISettingRepository Settings { get; }
    ITwoFactorRepository TwoFactors { get; }
    IExternalLoginRepository ExternalLogins { get; }
    IAuditLogRepository AuditLogs { get; }
    IImportBatchReceiptRepository ImportBatchReceipts { get; }
}
