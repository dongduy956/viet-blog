using Auth.Domain.Entities;
using Contracts.Interfaces;

namespace Auth.Domain.Interfaces;

public interface ISettingRepository : IRepository<SettingEntity>
{
    Task<List<SettingEntity>> GetPublicAsync(CancellationToken cancellationToken = default);
    Task<SettingEntity?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
    Task<List<SettingEntity>> GetByKeysAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default);
}
