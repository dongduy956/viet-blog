using Auth.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks.Avro;
using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Auth.Infrastructure.Sinks;

public sealed class RoleSearchService(
    AuthDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration) : IRoleSearchService
{
    private static readonly object RoleIndexDefinition = ElasticsearchIndexDefinition.Create(
        new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["code"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixShortAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?>
                {
                    ["keyword"] = ElasticsearchFields.Keyword(ignoreAbove: null)
                }),
            ["name"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?>
                {
                    ["keyword"] = ElasticsearchFields.Keyword(),
                    ["standard"] = ElasticsearchFields.Text()
                }),
            ["description"] = ElasticsearchFields.Text(),
            ["isSystem"] = ElasticsearchFields.Boolean(),
            ["isActive"] = ElasticsearchFields.Boolean(),
            ["grantAllPermissions"] = ElasticsearchFields.Boolean(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date()
        });

    private readonly string indexName = configuration["RoleSearch:Index"] ?? "roles";

    public Task EnsureCreatedAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.EnsureCreatedAsync(
            indexName,
            RoleIndexDefinition,
            cancellationToken);

    public Task EnsureDeletedAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.EnsureDeletedAsync(indexName, cancellationToken);

    public Task DisableRefreshAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.SetRefreshIntervalAsync(indexName, "-1", cancellationToken);

    public Task EnableRefreshAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.SetRefreshIntervalAsync(indexName, "3s", cancellationToken);

    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.RefreshAsync(indexName, cancellationToken);

    public Task<ElasticsearchSearchResult> SearchAsync(
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default)
    {
        return elasticsearchClient.SearchAsync(
            indexName,
            body,
            routing,
            cancellationToken);
    }

    public Task<ElasticsearchSearchResult> ScrollAsync(
        object? body = null,
        string? scrollId = null,
        string scroll = "1m",
        object? routing = null,
        CancellationToken cancellationToken = default) =>
        elasticsearchClient.ScrollAsync(
            indexName,
            body,
            scrollId,
            scroll,
            routing,
            cancellationToken);

    public Task ClearScrollAsync(
        string scrollId,
        CancellationToken cancellationToken = default) =>
        elasticsearchClient.ClearScrollAsync(scrollId, cancellationToken);

    public async Task<IEnumerable<(EntityKey Key, Role? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size)
    {
        var events = await dbContext.Roles
            .AsNoTracking()
            .Where(role => sinceId == null || role.Id < sinceId)
            .OrderByDescending(role => role.Id)
            .Take(size)
            .Select(role => new RoleCdcEvent
            {
                Id = role.Id,
                IsDeleted = role.DeletedAt != null
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, Role? Value)>> GetAggregateDataAsync(
        params RoleCdcEvent[] events) => await EnrichAsync(events).ToArrayAsync();

    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, Role? Value)> data)
    {
        var operations = data
            .Where(item => item.Value is null || item.Value.ActionType != ActionType.Event)
            .Select(item => item.Value is null
                ? ElasticsearchBulkOperation.Delete(indexName, item.Key.Id)
                : ElasticsearchBulkOperation.IndexDocument(
                    indexName,
                    item.Value.Id,
                    new
                    {
                        id = item.Value.Id,
                        code = item.Value.Code,
                        name = item.Value.Name,
                        description = item.Value.Description,
                        isSystem = item.Value.IsSystem,
                        isActive = item.Value.IsActive,
                        grantAllPermissions = item.Value.GrantAllPermissions,
                        createdAt = new DateTime(item.Value.CreatedAt, DateTimeKind.Utc),
                        updatedAt = new DateTime(item.Value.UpdatedAt, DateTimeKind.Utc)
                    }))
            .ToArray();

        return elasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, Role? Value)> EnrichAsync(
        params RoleCdcEvent[] events)
    {
        if (events is null || events.Length == 0)
            yield break;

        foreach (var deleted in events.Where(item => item.IsDeleted))
            yield return (new EntityKey { Id = deleted.Id }, null);

        var activeEvents = events.Where(item => !item.IsDeleted).ToList();

        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var roles = await dbContext.Roles
            .AsNoTracking()
            .Where(role => ids.Contains(role.Id))
            .ToListAsync();

        foreach (var role in roles)
        {
            var roleEvents = activeEvents.Where(item => item.Id == role.Id).ToArray();
            foreach (var actionType in roleEvents.Select(item => item.ActionType).Distinct())
                yield return (
                        new EntityKey { Id = role.Id },
                        new Role
                        {
                            Id = role.Id,
                            Code = role.Code,
                            Name = role.Name,
                            Description = role.Description,
                            IsSystem = role.IsSystem,
                            IsActive = role.IsActive,
                            GrantAllPermissions = role.GrantAllPermissions,
                            CreatedAt = role.CreatedAt.Ticks,
                            UpdatedAt = role.UpdatedAt.Ticks,
                            Updates = [.. roleEvents
                                .Where(item => item.ActionType == actionType)
                                .SelectMany(item => item.Updates)],
                            ActionType = actionType
                        });
        }
    }

}
