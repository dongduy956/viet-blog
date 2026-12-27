using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Auth.Infrastructure.Persistence;

public class RoleRepository : Repository<RoleEntity>, IRoleRepository
{
    public RoleRepository(AuthDbContext context) : base(context) { }

    public async Task<bool> IsCodeTakenAsync(string code, CancellationToken cancellationToken = default)
        => await DbSet.AnyAsync(r => r.Code == code, cancellationToken);

    public Task<bool> IsNameTakenAsync(
        string name,
        long? excludeId = null,
        CancellationToken cancellationToken = default) =>
        DbSet.AnyAsync(role => role.Name == name && (!excludeId.HasValue || role.Id != excludeId.Value), cancellationToken);
}
