using Contracts.Interfaces;
using Auth.Domain.Entities;

namespace Auth.Domain.Interfaces;

public class ModuleActionInfo
{
    public long ModuleId { get; set; }
    public string ActionCode { get; set; } = string.Empty;
    public string ActionName { get; set; } = string.Empty;
    public string? ActionDescription { get; set; }
    public long ActionBitValue { get; set; }
}

public interface IModuleActionRepository : IRepository<ModuleActionEntity>
{
    Task<Dictionary<long, List<ModuleActionInfo>>> GetActiveGroupedByModuleAsync(CancellationToken cancellationToken = default);
}
