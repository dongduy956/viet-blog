using Kafka.Sink.Serialization.Avro;
using Media.Domain.Entities;
using Media.Infrastructure.Persistence;
using Media.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure.Sinks;

public sealed class MediaFileSearchService(MediaDbContext dbContext) : IMediaFileSearchService
{
    public async Task<IEnumerable<(EntityKey Key, MediaFileSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size)
    {
        var events = await dbContext.MediaFiles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(file => sinceId == null || file.Id < sinceId)
            .OrderByDescending(file => file.Id)
            .Take(size)
            .Select(file => new MediaFileCdcEvent
            {
                Id = file.Id,
                IsDeleted = file.DeletedAt != null,
                ActionType = MediaFileActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, MediaFileSearch? Value)>> GetAggregateDataAsync(
        params MediaFileCdcEvent[] events) =>
        await EnrichAsync(events).ToArrayAsync();

    private async IAsyncEnumerable<(EntityKey Key, MediaFileSearch? Value)> EnrichAsync(
        params MediaFileCdcEvent[] events)
    {
        if (events.Length == 0)
            yield break;

        var latestEvents = LatestEvents(events);
        var deletedIds = latestEvents
            .Where(item => item.IsDeleted)
            .Select(item => item.Id)
            .Distinct()
            .ToHashSet();

        foreach (var deletedId in deletedIds)
            yield return (new EntityKey { Id = deletedId }, null);

        var activeEvents = latestEvents
            .Where(item => !item.IsDeleted)
            .ToArray();
        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var files = await dbContext.MediaFiles
            .AsNoTracking()
            .Where(file => ids.Contains(file.Id))
            .ToListAsync();

        foreach (var file in files)
        {
            foreach (var actionType in activeEvents
                         .Where(item => item.Id == file.Id)
                         .Select(item => item.ActionType)
                         .Distinct())
            {
                yield return (new EntityKey { Id = file.Id }, MapFile(file, actionType));
            }
        }
    }

    private static MediaFileCdcEvent[] LatestEvents(MediaFileCdcEvent[] events) =>
        events
            .Select((item, index) => new { item, index })
            .GroupBy(entry => entry.item.Id)
            .Select(group => group.MaxBy(entry => entry.index)!.item)
            .ToArray();

    private static MediaFileSearch MapFile(MediaFileEntity file, MediaFileActionType actionType) =>
        new()
        {
            Id = file.Id,
            MimeType = file.MimeType,
            FileSize = file.FileSize,
            AltText = file.AltText,
            CreatedAt = file.CreatedAt.Ticks,
            ActionType = actionType
        };
}
