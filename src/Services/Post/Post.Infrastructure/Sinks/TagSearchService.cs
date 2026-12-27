using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Post.Infrastructure.Sinks;

public sealed class TagSearchService(
    PostDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration)
    : ElasticsearchSearchServiceBase(
        elasticsearchClient,
        configuration["TagSearch:Index"] ?? "tags",
        IndexDefinition),
        ITagSearchService
{
    private static readonly object IndexDefinition = ElasticsearchIndexDefinition.Create(
        new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["name"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?> { ["keyword"] = ElasticsearchFields.Keyword() }),
            ["slug"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?> { ["keyword"] = ElasticsearchFields.Keyword(ignoreAbove: null) }),
            ["description"] = ElasticsearchFields.Text(),
            ["isActive"] = ElasticsearchFields.Boolean(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date()
        });

    public async Task<IEnumerable<(EntityKey Key, TagSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size)
    {
        var events = await dbContext.Tags
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tag => sinceId == null || tag.Id < sinceId)
            .OrderByDescending(tag => tag.Id)
            .Take(size)
            .Select(tag => new TagCdcEvent
            {
                Id = tag.Id,
                IsDeleted = tag.DeletedAt != null,
                ActionType = TagActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, TagSearch? Value)>> GetAggregateDataAsync(
        params TagCdcEvent[] events) => await EnrichAsync(events).ToArrayAsync();

    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, TagSearch? Value)> data)
    {
        var operations = data
            .Where(item => item.Value is null || item.Value.ActionType != TagActionType.Event)
            .Select(item => item.Value is null
                ? ElasticsearchBulkOperation.Delete(IndexName, item.Key.Id)
                : ElasticsearchBulkOperation.IndexDocument(IndexName, item.Value.Id, new
                {
                    id = item.Value.Id,
                    name = item.Value.Name,
                    slug = item.Value.Slug,
                    description = item.Value.Description,
                    isActive = item.Value.IsActive,
                    createdAt = new DateTime(item.Value.CreatedAt, DateTimeKind.Utc),
                    updatedAt = new DateTime(item.Value.UpdatedAt, DateTimeKind.Utc)
                }))
            .ToArray();

        return ElasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, TagSearch? Value)> EnrichAsync(
        params TagCdcEvent[] events)
    {
        if (events.Length == 0)
            yield break;

        foreach (var deleted in events.Where(item => item.IsDeleted))
            yield return (new EntityKey { Id = deleted.Id }, null);

        var activeEvents = events.Where(item => !item.IsDeleted).ToArray();
        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var tags = await dbContext.Tags
            .AsNoTracking()
            .Where(tag => ids.Contains(tag.Id))
            .ToListAsync();

        foreach (var tag in tags)
        {
            var tagEvents = activeEvents.Where(item => item.Id == tag.Id).ToArray();
            foreach (var actionType in tagEvents.Select(item => item.ActionType).Distinct())
            {
                yield return (new EntityKey { Id = tag.Id }, new TagSearch
                {
                    Id = tag.Id,
                    Name = tag.Name,
                    Slug = tag.Slug,
                    Description = tag.Description,
                    IsActive = tag.IsActive,
                    CreatedAt = tag.CreatedAt.Ticks,
                    UpdatedAt = tag.UpdatedAt.Ticks,
                    Updates = [.. tagEvents
                        .Where(item => item.ActionType == actionType)
                        .SelectMany(item => item.Updates)],
                    ActionType = actionType
                });
            }
        }
    }
}
