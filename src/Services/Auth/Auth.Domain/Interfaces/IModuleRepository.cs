using Contracts.Interfaces;
using Auth.Domain.Entities;

namespace Auth.Domain.Interfaces;

public interface IModuleRepository : IRepository<ModuleEntity>
{
    Task<List<ModuleEntity>> GetActiveOrderedAsync(CancellationToken cancellationToken = default);
}
