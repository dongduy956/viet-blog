using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

public sealed class CommentSearchService(PostDbContext dbContext) : ICommentSearchService
{
    public async Task<IEnumerable<(EntityKey Key, CommentSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size)
    {
        var events = await dbContext.Comments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(comment => sinceId == null || comment.Id < sinceId)
            .OrderByDescending(comment => comment.Id)
            .Take(size)
            .Select(comment => new CommentCdcEvent
            {
                Id = comment.Id,
                IsDeleted = comment.DeletedAt != null,
                ActionType = CommentActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, CommentSearch? Value)>> GetAggregateDataAsync(
        params CommentCdcEvent[] events) =>
        await EnrichAsync(events).ToArrayAsync();

    private async IAsyncEnumerable<(EntityKey Key, CommentSearch? Value)> EnrichAsync(
        params CommentCdcEvent[] events)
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

        var comments = await dbContext.Comments
            .AsNoTracking()
            .Where(comment => ids.Contains(comment.Id))
            .ToListAsync();

        foreach (var comment in comments)
        {
            foreach (var actionType in activeEvents
                         .Where(item => item.Id == comment.Id)
                         .Select(item => item.ActionType)
                         .Distinct())
            {
                yield return (new EntityKey { Id = comment.Id }, MapComment(comment, actionType));
            }
        }
    }

    private static CommentCdcEvent[] LatestEvents(CommentCdcEvent[] events) =>
        events
            .Select((item, index) => new { item, index })
            .GroupBy(entry => entry.item.Id)
            .Select(group => group.MaxBy(entry => entry.index)!.item)
            .ToArray();

    private static CommentSearch MapComment(
        Post.Domain.Entities.CommentEntity comment,
        CommentActionType actionType) =>
        new()
        {
            Id = comment.Id,
            PostId = comment.PostId,
            Status = comment.Status,
            CreatedAt = comment.CreatedAt.Ticks,
            UpdatedAt = comment.UpdatedAt.Ticks,
            ActionType = actionType
        };
}
