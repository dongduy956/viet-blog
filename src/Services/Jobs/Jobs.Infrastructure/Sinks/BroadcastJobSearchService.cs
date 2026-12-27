using System.Text.Json;
using Elasticsearch;
using Jobs.Application.Broadcasts;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Jobs.Infrastructure.Persistence;
using Jobs.Infrastructure.Sinks.Avro;
using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Jobs.Infrastructure.Sinks;

public sealed class BroadcastJobSearchService(
    JobsDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration) : IBroadcastJobSearchService
{
    private static readonly object IndexDefinition = ElasticsearchIndexDefinition.Create(
        new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["requestedBy"] = ElasticsearchFields.Long(),
            ["status"] = ElasticsearchFields.Keyword(ignoreAbove: 20),
            ["progress"] = ElasticsearchFields.Long(),
            ["attempts"] = ElasticsearchFields.Integer(),
            ["isScheduled"] = ElasticsearchFields.Boolean(),
            ["scheduledAt"] = ElasticsearchFields.Date(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date(),
            ["startedAt"] = ElasticsearchFields.Date(),
            ["completedAt"] = ElasticsearchFields.Date(),
            ["channel"] = ElasticsearchFields.Keyword(ignoreAbove: 50),
            ["subject"] = ElasticsearchFields.Text(),
            ["recipientCount"] = ElasticsearchFields.Integer(),
            ["succeeded"] = ElasticsearchFields.Integer(),
            ["failed"] = ElasticsearchFields.Integer()
        });

    private readonly string indexName =
        configuration["BroadcastJobSearch:Index"] ?? "broadcast-jobs";

    public Task EnsureCreatedAsync(CancellationToken cancellationToken = default) =>
        elasticsearchClient.EnsureCreatedAsync(indexName, IndexDefinition, cancellationToken);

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
        CancellationToken cancellationToken = default) =>
        elasticsearchClient.SearchAsync(indexName, body, routing, cancellationToken);

    public async Task<IReadOnlyList<long>> SearchIdsAsync(
        BroadcastJobQuery query,
        CancellationToken cancellationToken = default)
    {
        var sortOrder = query.Before ? "asc" : "desc";
        var result = await SearchAsync(
            new
            {
                size = query.Limit + 1,
                sort = new object[]
                {
                    new { createdAt = sortOrder },
                    new { id = sortOrder }
                },
                query = BuildQuery(query)
            },
            cancellationToken: cancellationToken);
        return result.Ids;
    }

    public async Task<IEnumerable<(EntityKey Key, BroadcastJob? Value)>>
        GetAggregateDataAsync(long? sinceId, int size)
    {
        var events = await dbContext.Jobs
            .AsNoTracking()
            .Where(job => job.JobType == JobType.Broadcast)
            .Where(job => sinceId == null || job.Id < sinceId)
            .OrderByDescending(job => job.Id)
            .Take(size)
            .Select(job => new BroadcastJobCdcEvent
            {
                Id = job.Id,
                ActionType = BroadcastJobActionType.Init
            })
            .ToArrayAsync();

        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, BroadcastJob? Value)>>
        GetAggregateDataAsync(params BroadcastJobCdcEvent[] events) =>
       await EnrichAsync(events).ToArrayAsync();

    public Task<int> IndexToElsAsync(
        IEnumerable<(EntityKey Key, BroadcastJob? Value)> data)
    {
        var operations = data
            .Where(item =>
                item.Value is null ||
                item.Value.ActionType != BroadcastJobActionType.Event)
            .Select(item => item.Value is null
                ? ElasticsearchBulkOperation.Delete(indexName, item.Key.Id)
                : ElasticsearchBulkOperation.IndexDocument(
                    indexName,
                    item.Value.Id,
                    new
                    {
                        id = item.Value.Id,
                        requestedBy = item.Value.RequestedBy,
                        status = item.Value.Status,
                        progress = item.Value.Progress,
                        attempts = item.Value.Attempts,
                        isScheduled = item.Value.IsScheduled,
                        scheduledAt = item.Value.ScheduledAt.HasValue
                            ? Utc(item.Value.ScheduledAt.Value)
                            : (DateTime?)null,
                        createdAt = Utc(item.Value.CreatedAt),
                        updatedAt = Utc(item.Value.UpdatedAt),
                        startedAt = item.Value.StartedAt.HasValue
                            ? Utc(item.Value.StartedAt.Value)
                            : (DateTime?)null,
                        completedAt = item.Value.CompletedAt.HasValue
                            ? Utc(item.Value.CompletedAt.Value)
                            : (DateTime?)null,
                        channel = item.Value.Channel,
                        subject = item.Value.Subject,
                        recipientCount = item.Value.RecipientCount,
                        succeeded = item.Value.Succeeded,
                        failed = item.Value.Failed
                    }))
            .ToArray();

        return elasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, BroadcastJob? Value)>
        EnrichAsync(params BroadcastJobCdcEvent[] events)
    {
        if (events is null || events.Length == 0)
            yield break;

        var result = new List<(EntityKey Key, BroadcastJob? Value)>();
        foreach (var deleted in events.Where(item => item.IsDeleted))
            yield return (new EntityKey { Id = deleted.Id }, null);

        var activeEvents = events.Where(item => !item.IsDeleted).ToList();

        var ids = activeEvents.Select(item => item.Id).Distinct().ToArray();
        if (ids.Length == 0)
            yield break;

        var jobsById = await dbContext.Jobs
            .AsNoTracking()
            .Where(job => ids.Contains(job.Id))
            .ToDictionaryAsync(job => job.Id);

        foreach (var id in ids)
        {
            if (!jobsById.TryGetValue(id, out var job) || job.JobType != JobType.Broadcast)
            {
                result.Add((new EntityKey { Id = id }, null));
                continue;
            }

            var metadata = ReadMetadata(job);
            var resultCounts = ReadResultCounts(job.ResultJson);
            var jobEvents = activeEvents.Where(item => item.Id == id).ToArray();
            foreach (var actionType in jobEvents
                         .Select(item => item.ActionType)
                         .Distinct())
            {
                yield return (
                     new EntityKey { Id = job.Id },
                     new BroadcastJob
                     {
                         Id = job.Id,
                         RequestedBy = job.RequestedBy,
                         Status = job.Status.ToString().ToLowerInvariant(),
                         Progress = job.Progress,
                         Attempts = job.Attempts,
                         IsScheduled = job.ScheduledAt.HasValue,
                         ScheduledAt = job.ScheduledAt?.Ticks,
                         CreatedAt = job.CreatedAt.Ticks,
                         UpdatedAt = job.UpdatedAt.Ticks,
                         StartedAt = job.StartedAt?.Ticks,
                         CompletedAt = job.CompletedAt?.Ticks,
                         Channel = metadata.Channel,
                         Subject = metadata.Subject,
                         RecipientCount = metadata.RecipientCount,
                         Succeeded = resultCounts.Succeeded,
                         Failed = resultCounts.Failed,
                         Updates = jobEvents
                             .Where(item => item.ActionType == actionType)
                             .SelectMany(item => item.Updates)
                             .ToList(),
                         ActionType = actionType
                     });
            }
        }

    }

    private static Dictionary<string, object?> BuildQuery(BroadcastJobQuery query)
    {
        var filter = new List<object>();
        var cursorQuery = BuildCursorQuery(query);
        if (!cursorQuery.ContainsKey("match_all"))
            filter.Add(cursorQuery);
        if (query.JobId.HasValue)
            filter.Add(ElasticsearchQuery.Term("id", query.JobId.Value));
        if (query.Status.HasValue)
        {
            filter.Add(ElasticsearchQuery.Term(
                "status",
                query.Status.Value.ToString().ToLowerInvariant()));
        }
        if (query.IsScheduled.HasValue)
            filter.Add(ElasticsearchQuery.Term("isScheduled", query.IsScheduled.Value));
        if (query.CreatedAtFrom.HasValue || query.CreatedAtTo.HasValue)
        {
            filter.Add(ElasticsearchQuery.Range(
                "createdAt",
                gte: query.CreatedAtFrom,
                lte: query.CreatedAtTo));
        }

        return filter.Count == 0
            ? ElasticsearchQuery.MatchAll()
            : ElasticsearchQuery.Bool(filter: filter);
    }

    private static Dictionary<string, object?> BuildCursorQuery(BroadcastJobQuery query)
    {
        if (!query.CursorCreatedAt.HasValue)
            return ElasticsearchQuery.MatchAll();

        return ElasticsearchQuery.Should(
            ElasticsearchQuery.Range(
                "createdAt",
                gt: query.Before ? query.CursorCreatedAt : null,
                lt: query.Before ? null : query.CursorCreatedAt),
            ElasticsearchQuery.Filter(
                ElasticsearchQuery.Term("createdAt", query.CursorCreatedAt.Value),
                ElasticsearchQuery.Range(
                    "id",
                    gt: query.Before ? query.CursorId : null,
                    lt: query.Before ? null : query.CursorId)));
    }

    private static (string Channel, string Subject, int RecipientCount) ReadMetadata(
        JobEntity job)
    {
        try
        {
            var request = BroadcastJobSerializer.Parse(job);
            return (
                request.Channel.ToString().ToLowerInvariant(),
                request.SubjectTemplate,
                request.Recipients.Count);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or JsonException)
        {
            return (string.Empty, string.Empty, 0);
        }
    }

    private static (int Succeeded, int Failed) ReadResultCounts(string? resultJson)
    {
        try
        {
            var result = BroadcastJobSerializer.ParseResult(resultJson);
            return (result?.Succeeded ?? 0, result?.Failed ?? 0);
        }
        catch (JsonException)
        {
            return (0, 0);
        }
    }

    private static DateTime Utc(long ticks) => new(ticks, DateTimeKind.Utc);
}

public sealed class BroadcastJobCdcEvent
{
    public long Id { get; init; }
    public bool IsDeleted { get; init; }
    public List<BroadcastJobUpdate> Updates { get; init; } = [];
    public BroadcastJobActionType ActionType { get; init; }
}
