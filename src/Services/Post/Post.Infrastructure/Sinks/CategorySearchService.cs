using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Post.Infrastructure.Sinks;

public sealed class CategorySearchService(
    PostDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration)
    : ElasticsearchSearchServiceBase(
        elasticsearchClient,
        configuration["CategorySearch:Index"] ?? "categories",
        IndexDefinition),
        ICategorySearchService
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
            ["parentId"] = ElasticsearchFields.Long(),
            ["parentName"] = ElasticsearchFields.Text(),
            ["sortOrder"] = ElasticsearchFields.Integer(),
            ["isActive"] = ElasticsearchFields.Boolean(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date()
        });

    public async Task<IEnumerable<(EntityKey Key, CategorySearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size)
    {
        var events = await dbContext.Categories
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(category => sinceId == null || category.Id < sinceId)
            .OrderByDescending(category => category.Id)
            .Take(size)
            .Select(category => new CategoryCdcEvent
            {
                Id = category.Id,
                IsDeleted = category.DeletedAt != null,
                ActionType = CategoryActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, CategorySearch? Value)>> GetAggregateDataAsync(
        params CategoryCdcEvent[] events)
    {
        var expandedEvents = await AddDependentEventsAsync(events);
        return await EnrichAsync(expandedEvents).ToArrayAsync();
    }

    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, CategorySearch? Value)> data)
    {
        var operations = data
            .Where(item => item.Value is null || item.Value.ActionType != CategoryActionType.Event)
            .Select(item => item.Value is null
                ? ElasticsearchBulkOperation.Delete(IndexName, item.Key.Id)
                : ElasticsearchBulkOperation.IndexDocument(IndexName, item.Value.Id, new
                {
                    id = item.Value.Id,
                    name = item.Value.Name,
                    slug = item.Value.Slug,
                    description = item.Value.Description,
                    parentId = item.Value.ParentId,
                    parentName = item.Value.ParentName,
                    sortOrder = item.Value.SortOrder,
                    isActive = item.Value.IsActive,
                    createdAt = new DateTime(item.Value.CreatedAt, DateTimeKind.Utc),
                    updatedAt = new DateTime(item.Value.UpdatedAt, DateTimeKind.Utc)
                }))
            .ToArray();

        return ElasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, CategorySearch? Value)> EnrichAsync(
        params CategoryCdcEvent[] events)
    {
        if (events.Length == 0)
            yield break;

        foreach (var deleted in events.Where(item => item.IsDeleted))
            yield return (new EntityKey { Id = deleted.Id }, null);

        var activeEvents = events.Where(item => !item.IsDeleted).ToArray();
        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var categories = await dbContext.Categories
            .AsNoTracking()
            .Include(category => category.Parent)
            .Where(category => ids.Contains(category.Id))
            .ToListAsync();

        foreach (var category in categories)
        {
            var categoryEvents = activeEvents.Where(item => item.Id == category.Id).ToArray();
            foreach (var actionType in categoryEvents.Select(item => item.ActionType).Distinct())
            {
                yield return (new EntityKey { Id = category.Id }, new CategorySearch
                {
                    Id = category.Id,
                    Name = category.Name,
                    Slug = category.Slug,
                    Description = category.Description,
                    ParentId = category.ParentId,
                    ParentName = category.Parent?.Name,
                    SortOrder = category.SortOrder,
                    IsActive = category.IsActive,
                    CreatedAt = category.CreatedAt.Ticks,
                    UpdatedAt = category.UpdatedAt.Ticks,
                    Updates = [.. categoryEvents
                        .Where(item => item.ActionType == actionType)
                        .SelectMany(item => item.Updates)],
                    ActionType = actionType
                });
            }
        }
    }

    private async Task<CategoryCdcEvent[]> AddDependentEventsAsync(CategoryCdcEvent[] events)
    {
        if (events.Length == 0)
            return events;

        var eventIds = events.Select(item => item.Id).Distinct().ToArray();
        var childIds = await dbContext.Categories
            .AsNoTracking()
            .Where(category =>
                category.ParentId.HasValue &&
                eventIds.Contains(category.ParentId.Value) &&
                !eventIds.Contains(category.Id))
            .Select(category => category.Id)
            .ToArrayAsync();

        return
        [
            .. events,
            .. childIds.Select(id => new CategoryCdcEvent
            {
                Id = id,
                ActionType = CategoryActionType.Update
            })
        ];
    }
}
