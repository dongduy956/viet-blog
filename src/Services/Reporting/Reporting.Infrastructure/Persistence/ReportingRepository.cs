using Contracts.Persistence;
using Microsoft.EntityFrameworkCore;
using Reporting.Domain.Entities;

namespace Reporting.Infrastructure.Persistence;

public sealed class ReportingRepository<TEntity>(ReportingDbContext context)
    : Repository<TEntity>(context)
    where TEntity : class, IReportEntity
{
    public Task<Dictionary<long, TEntity>> GetByIdsAsync(
        long[] ids,
        CancellationToken cancellationToken = default) =>
        DbSet
            .Where(entity => ids.Contains(entity.Id))
            .ToDictionaryAsync(entity => entity.Id, cancellationToken);

    public async Task UpsertAsync(
        TEntity entity,
        Dictionary<long, TEntity> trackedEntities,
        CancellationToken cancellationToken = default)
    {
        if (!trackedEntities.TryGetValue(entity.Id, out var current))
        {
            await DbSet.AddAsync(entity, cancellationToken);
            trackedEntities[entity.Id] = entity;
            return;
        }

        var entry = Context.Entry(current);
        if (entry.State == EntityState.Deleted)
            entry.State = EntityState.Modified;
        entry.CurrentValues.SetValues(entity);
    }

    public void DeleteById(long id, Dictionary<long, TEntity> trackedEntities)
    {
        if (!trackedEntities.TryGetValue(id, out var current))
            return;

        DbSet.Remove(current);
        if (Context.Entry(current).State == EntityState.Detached)
            trackedEntities.Remove(id);
    }
}
