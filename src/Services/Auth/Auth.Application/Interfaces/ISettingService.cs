using Contracts.Protos.Auth;
using Contracts.Results;

namespace Auth.Application.Interfaces;

public interface ISettingService
{
    Task<ServiceResult<SettingCatalog>> ListAsync(
        SettingParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<SettingCatalog>> ListPublicAsync(
        SettingParams request,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UpdateSettingResult>> UpdateAsync(
        SettingUpdate request,
        long updatedBy,
        CancellationToken cancellationToken = default);
}
