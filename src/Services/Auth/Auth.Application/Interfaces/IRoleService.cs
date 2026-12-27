using Contracts.Protos.Auth;
using Contracts.Protos.Imports;
using Contracts.Results;

namespace Auth.Application.Interfaces;

public interface IRoleService
{
    Task<ServiceResult<RoleDetail>> GetByIdAsync(
        RoleLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<RoleDetail>> CreateAsync(
        RoleCreation request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<RoleDetail>> UpdateAsync(
        RoleUpdate request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<DeleteRoleResult>> DeleteAsync(
        RoleLookup request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<RoleCatalog>> ListAsync(
        RoleParams request,
        CancellationToken cancellationToken = default);
    Task<ImportBatchResult> ImportAsync(
        RoleImportBatch request,
        CancellationToken cancellationToken = default);
}

