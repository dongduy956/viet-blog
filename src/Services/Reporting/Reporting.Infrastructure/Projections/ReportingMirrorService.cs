using Confluent.Kafka;
using Kafka.Sink.Serialization.Avro;
using Reporting.Domain.Entities;
using Reporting.Infrastructure.Persistence;

namespace Reporting.Infrastructure.Projections;

public sealed class ReportingMirrorService<TEntity>(
    ReportingRepository<TEntity> repository,
    ReportingUnitOfWork unitOfWork)
    where TEntity : class, IReportEntity
{
    public async Task ApplyAsync<TAvro>(
        IEnumerable<ConsumeResult<EntityKey, TAvro>> messages,
        Func<TAvro, TEntity> map,
        CancellationToken cancellationToken)
        where TAvro : class
    {
        var changes = messages
            .Select(message =>
            {
                var id = message.Message.Key.Id;
                if (message.Message.Value is null)
                    return (Id: id, Entity: (TEntity?)null);

                var entity = map(message.Message.Value);
                entity.Id = id;
                return (Id: id, Entity: entity);
            })
            .ToArray();

        var trackedEntities = await repository.GetByIdsAsync(
            changes.Select(change => change.Id).Distinct().ToArray(),
            cancellationToken);

        foreach (var change in changes)
        {
            if (change.Entity is null)
                repository.DeleteById(change.Id, trackedEntities);
            else
                await repository.UpsertAsync(change.Entity, trackedEntities, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        unitOfWork.ClearTracking();
    }
}
