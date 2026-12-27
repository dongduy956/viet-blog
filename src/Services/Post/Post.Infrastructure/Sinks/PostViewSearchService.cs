using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

public sealed class PostViewSearchService(PostDbContext dbContext) : IPostViewSearchService
{
    public async Task<IEnumerable<(EntityKey Key, PostViewSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size)
    {
        var events = await dbContext.PostViews
            .AsNoTracking()
            .Where(view => sinceId == null || view.Id < sinceId)
            .OrderByDescending(view => view.Id)
            .Take(size)
            .Select(view => new PostViewCdcEvent
            {
                Id = view.Id,
                ActionType = PostViewActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, PostViewSearch? Value)>> GetAggregateDataAsync(
        params PostViewCdcEvent[] events) =>
        await EnrichAsync(events).ToArrayAsync();

    private async IAsyncEnumerable<(EntityKey Key, PostViewSearch? Value)> EnrichAsync(
        params PostViewCdcEvent[] events)
    {
        if (events.Length == 0)
            yield break;

        var deletedIds = events
            .Where(item => item.IsDeleted)
            .Select(item => item.Id)
            .Distinct()
            .ToHashSet();

        foreach (var deletedId in deletedIds)
            yield return (new EntityKey { Id = deletedId }, null);

        var activeEvents = events
            .Where(item => !item.IsDeleted && !deletedIds.Contains(item.Id))
            .ToArray();
        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var views = await dbContext.PostViews
            .AsNoTracking()
            .Where(view => ids.Contains(view.Id))
            .ToListAsync();

        foreach (var view in views)
        {
            foreach (var actionType in activeEvents
                         .Where(item => item.Id == view.Id)
                         .Select(item => item.ActionType)
                         .Distinct())
            {
                yield return (new EntityKey { Id = view.Id }, MapView(view, actionType));
            }
        }
    }

    private static PostViewSearch MapView(PostViewEntity view, PostViewActionType actionType) =>
        new()
        {
            Id = view.Id,
            PostId = view.PostId,
            ViewedAt = view.ViewedAt.Ticks,
            ActionType = actionType
        };
}
