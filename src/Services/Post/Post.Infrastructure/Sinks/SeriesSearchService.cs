using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Post.Infrastructure.Sinks;

public sealed class SeriesSearchService(
    PostDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration)
    : ElasticsearchSearchServiceBase(
        elasticsearchClient,
        configuration["SeriesSearch:Index"] ?? "series",
        IndexDefinition),
        ISeriesSearchService
{
    private static readonly object IndexDefinition = ElasticsearchIndexDefinition.Create(
        new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["title"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?> { ["keyword"] = ElasticsearchFields.Keyword() }),
            ["slug"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?> { ["keyword"] = ElasticsearchFields.Keyword(ignoreAbove: null) }),
            ["description"] = ElasticsearchFields.Text(),
            ["coverMediaId"] = ElasticsearchFields.Long(),
            ["isActive"] = ElasticsearchFields.Boolean(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date()
        });

    public async Task<IEnumerable<(EntityKey Key, SeriesSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size)
    {
        var events = await dbContext.Series
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(series => sinceId == null || series.Id < sinceId)
            .OrderByDescending(series => series.Id)
            .Take(size)
            .Select(series => new SeriesCdcEvent
            {
                Id = series.Id,
                IsDeleted = series.DeletedAt != null,
                ActionType = SeriesActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, SeriesSearch? Value)>> GetAggregateDataAsync(
        params SeriesCdcEvent[] events) => await EnrichAsync(events).ToArrayAsync();

    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, SeriesSearch? Value)> data)
    {
        var operations = data
            .Where(item => item.Value is null || item.Value.ActionType != SeriesActionType.Event)
            .Select(item => item.Value is null
                ? ElasticsearchBulkOperation.Delete(IndexName, item.Key.Id)
                : ElasticsearchBulkOperation.IndexDocument(IndexName, item.Value.Id, new
                {
                    id = item.Value.Id,
                    title = item.Value.Title,
                    slug = item.Value.Slug,
                    description = item.Value.Description,
                    coverMediaId = item.Value.CoverMediaId,
                    isActive = item.Value.IsActive,
                    createdAt = new DateTime(item.Value.CreatedAt, DateTimeKind.Utc),
                    updatedAt = new DateTime(item.Value.UpdatedAt, DateTimeKind.Utc)
                }))
            .ToArray();

        return ElasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, SeriesSearch? Value)> EnrichAsync(
        params SeriesCdcEvent[] events)
    {
        if (events.Length == 0)
            yield break;

        foreach (var deleted in events.Where(item => item.IsDeleted))
            yield return (new EntityKey { Id = deleted.Id }, null);

        var activeEvents = events.Where(item => !item.IsDeleted).ToArray();
        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var seriesItems = await dbContext.Series
            .AsNoTracking()
            .Where(series => ids.Contains(series.Id))
            .ToListAsync();

        foreach (var series in seriesItems)
        {
            var seriesEvents = activeEvents.Where(item => item.Id == series.Id).ToArray();
            foreach (var actionType in seriesEvents.Select(item => item.ActionType).Distinct())
            {
                yield return (new EntityKey { Id = series.Id }, new SeriesSearch
                {
                    Id = series.Id,
                    Title = series.Title,
                    Slug = series.Slug,
                    Description = series.Description,
                    CoverMediaId = series.CoverMediaId,
                    IsActive = series.IsActive,
                    CreatedAt = series.CreatedAt.Ticks,
                    UpdatedAt = series.UpdatedAt.Ticks,
                    Updates = [.. seriesEvents
                        .Where(item => item.ActionType == actionType)
                        .SelectMany(item => item.Updates)],
                    ActionType = actionType
                });
            }
        }
    }
}
