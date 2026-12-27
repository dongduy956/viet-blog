using Auth.Domain.Entities;
using Contracts.Interfaces;

namespace Auth.Domain.Interfaces;

public interface IRoleRepository : IRepository<RoleEntity>
{
    Task<bool> IsCodeTakenAsync(string code, CancellationToken cancellationToken = default);
    Task<bool> IsNameTakenAsync(string name, long? excludeId = null, CancellationToken cancellationToken = default);
}
