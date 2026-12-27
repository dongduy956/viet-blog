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
    IImportBatchReceiptRepository ImportBatchReceipts { get; }
}
