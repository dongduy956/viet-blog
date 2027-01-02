using Contracts.Common;
using Contracts.Protos.Imports;
using Contracts.Protos.Post;
using Contracts.Results;
using Elasticsearch;
using Post.Application.Interfaces;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Post.Infrastructure.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Post.Application.Services;

public class SeriesService(
    IPostUnitOfWork uow,
    IExportRelationResolver relations,
    ISeriesSearchService seriesSearchService) : ISeriesService
{
    public async Task<ServiceResult<SeriesDetail>> GetByIdAsync(
        SeriesLookup request,
        CancellationToken cancellationToken = default)
    {
        var series = await uow.Series.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => (request.Id > 0 ? s.Id == request.Id : s.Slug == request.Slug) && s.DeletedAt == null,
                cancellationToken);
        if (series == null)
            return ServiceResult<SeriesDetail>.Failure(ServiceError.NotFound("Series not found", "series_not_found"));
        var message = ToMessage(series);
        await AddPostCountsAsync([message], cancellationToken);
        return ServiceResult<SeriesDetail>.Success(new SeriesDetail { Series = message });
    }

    public async Task<ServiceResult<SeriesDetail>> CreateAsync(
        SeriesCreation request,
        CancellationToken cancellationToken = default)
    {
        if (await uow.Series.IsSlugTakenAsync(request.Slug, cancellationToken))
            return ServiceResult<SeriesDetail>.Failure(
                ServiceError.Conflict("Series slug already taken", "series_slug_taken", "slug"));

        var series = new SeriesEntity
        {
            Title = request.Title,
            Slug = request.Slug,
            Description = string.IsNullOrEmpty(request.Description) ? null : request.Description,
            CoverMediaId = request.CoverMediaId > 0 ? request.CoverMediaId : null,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        series = await uow.Series.AddAsync(series, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<SeriesDetail>.Success(
            new SeriesDetail { Series = ToMessage(series) });
    }

    public async Task<ServiceResult<SeriesDetail>> UpdateAsync(
        SeriesUpdate request,
        CancellationToken cancellationToken = default)
    {
        var series = await uow.Series
            .Where(s => s.Id == request.Id && s.DeletedAt == null)
            .FirstOrDefaultAsync(cancellationToken);
        if (series == null)
            return ServiceResult<SeriesDetail>.Failure(
                ServiceError.NotFound("Series not found", "series_not_found"));

        var slug = string.IsNullOrEmpty(request.Slug) ? null : request.Slug;
        if (slug != null && slug != series.Slug)
        {
            if (await uow.Series.IsSlugTakenAsync(slug, cancellationToken))
                return ServiceResult<SeriesDetail>.Failure(
                    ServiceError.Conflict("Series slug already taken", "series_slug_taken", "slug"));
            series.Slug = slug;
        }
        if (!string.IsNullOrEmpty(request.Title)) series.Title = request.Title;
        if (!string.IsNullOrEmpty(request.Description)) series.Description = request.Description;
        series.CoverMediaId = request.CoverMediaId > 0 ? request.CoverMediaId : null;
        series.IsActive = request.IsActive;

        series.UpdatedAt = DateTime.UtcNow;
        await uow.Series.UpdateAsync(series, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<SeriesDetail>.Success(
            new SeriesDetail { Series = ToMessage(series) });
    }

    public async Task<ServiceResult<DeleteSeriesResult>> DeleteAsync(
        SeriesLookup request,
        CancellationToken cancellationToken = default)
    {
        var series = await uow.Series
            .Where(s => s.Id == request.Id && s.DeletedAt == null)
            .FirstOrDefaultAsync(cancellationToken);
        if (series == null)
            return ServiceResult<DeleteSeriesResult>.Failure(
                ServiceError.NotFound("Series not found", "series_not_found"));
        series.DeletedAt = DateTime.UtcNow;
        series.UpdatedAt = DateTime.UtcNow;
        await uow.Series.UpdateAsync(series, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<DeleteSeriesResult>.Success(new DeleteSeriesResult { Success = true });
    }

    public async Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default)
    {
        var seriesList = await uow.Series.Query()
            .Where(s => request.Ids.Contains(s.Id) && s.DeletedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var series in seriesList)
        {
            series.DeletedAt = DateTime.UtcNow;
            series.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<BatchDeletionResult>.Success(new BatchDeletionResult
        {
            DeletedCount = seriesList.Count
        });
    }

    public async Task<ServiceResult<SeriesCatalog>> ListAsync(
        SeriesParams request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.After) && !string.IsNullOrEmpty(request.Before))
            return ServiceResult<SeriesCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<SeriesCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        request = request.Clone();
        request.Limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);

        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var fetchedRecords = HasFilters(request)
            ? await SearchSeriesAsync(request, cancellationToken)
            : await ListSeriesFromDatabaseAsync(request, cancellationToken);

        string EncodeSeriesCursor(SeriesEntity series) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = series.CreatedAt.Ticks,
            LastId = series.Id
        });

        var result = CursorPagination.ProcessPage(fetchedRecords, request.Limit, hasAfter, hasBefore, EncodeSeriesCursor);

        var seriesItems = result.Items.Select(ToMessage).ToArray();
        await AddPostCountsAsync(seriesItems, cancellationToken);
        try
        {
            var mediaNames = await relations.GetMediaNamesAsync(
                seriesItems.Select(series => series.CoverMediaId),
                cancellationToken);
            foreach (var series in seriesItems)
            {
                if (mediaNames.TryGetValue(series.CoverMediaId, out var mediaName))
                    series.CoverMediaName = mediaName;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return ServiceResult<SeriesCatalog>.Failure(
                ServiceError.Internal(
                    "Unable to resolve series cover names.",
                    "series_cover_lookup_failed"));
        }

        var response = new SeriesCatalog
        {
            Before = result.BeforeCursor ?? string.Empty,
            After = result.AfterCursor ?? string.Empty
        };
        response.Series.AddRange(seriesItems);
        return ServiceResult<SeriesCatalog>.Success(response);
    }

    public Task<ImportBatchResult> ImportAsync(
        SeriesImportBatch request,
        CancellationToken cancellationToken = default) =>
        ImportBatchProtocol.ExecuteAsync(
            request,
            request.Context,
            "series",
            request.Rows.Count,
            uow,
            uow.ImportBatchReceipts,
            (result, token) => ImportRowsAsync(request, result, token),
            cancellationToken);

    private async Task ImportRowsAsync(
        SeriesImportBatch request,
        ImportBatchResult result,
        CancellationToken cancellationToken)
    {
        var slugs = request.Rows.Select(row => row.Slug.Trim()).Distinct().ToArray();
        var existingSeries = await uow.Series.Query()
            .IgnoreQueryFilters()
            .Where(series => slugs.Contains(series.Slug))
            .ToListAsync(cancellationToken);
        var seriesBySlug = existingSeries.ToDictionary(series => series.Slug, StringComparer.Ordinal);
        var newSeries = new List<SeriesEntity>();

        foreach (var row in request.Rows)
        {
            result.Processed++;
            var title = row.Title.Trim();
            var slug = row.Slug.Trim();
            if (ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "title", title, 255) ||
                ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "slug", slug, 280))
                continue;

            seriesBySlug.TryGetValue(slug, out var series);
            if (series?.DeletedAt != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "series_deleted", "slug",
                    "A deleted series already uses this slug and cannot be restored by import.");
                continue;
            }

            var now = DateTime.UtcNow;
            if (series == null)
            {
                series = new SeriesEntity
                {
                    Title = title,
                    Slug = slug,
                    Description = string.IsNullOrWhiteSpace(row.Description) ? null : row.Description.Trim(),
                    CoverMediaId = row.HasCoverMediaId && row.CoverMediaId > 0 ? row.CoverMediaId : null,
                    IsActive = !row.HasIsActive || row.IsActive,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                newSeries.Add(series);
                seriesBySlug.Add(slug, series);
                result.Created++;
                continue;
            }

            series.Title = title;
            if (!string.IsNullOrWhiteSpace(row.Description))
                series.Description = row.Description.Trim();
            if (row.HasCoverMediaId)
                series.CoverMediaId = row.CoverMediaId > 0 ? row.CoverMediaId : null;
            if (row.HasIsActive)
                series.IsActive = row.IsActive;
            series.UpdatedAt = now;
            result.Updated++;
        }

        if (newSeries.Count > 0)
            await uow.Series.AddRangeAsync(newSeries, cancellationToken);
    }

    private async Task AddPostCountsAsync(
        IReadOnlyCollection<SeriesProfileMessage> series,
        CancellationToken cancellationToken)
    {
        var ids = series.Select(item => item.Id).ToArray();
        var now = DateTime.UtcNow;
        var counts = await uow.Series.Query().Where(item => ids.Contains(item.Id))
            .Select(item => new
            {
                item.Id,
                Count = item.Posts.LongCount(post =>
                    post.Status == "published" && post.PublishedAt != null && post.PublishedAt <= now)
            })
            .ToDictionaryAsync(item => item.Id, item => item.Count, cancellationToken);
        foreach (var item in series)
            item.PostCount = counts.GetValueOrDefault(item.Id);
    }

    private static SeriesProfileMessage ToMessage(SeriesEntity series) => new()
    {
        Id = series.Id,
        Title = series.Title,
        Slug = series.Slug,
        Description = series.Description ?? string.Empty,
        CoverMediaId = series.CoverMediaId ?? 0,
        IsActive = series.IsActive,
        CreatedAt = series.CreatedAt.ToString("O")
    };

    private async Task<List<SeriesEntity>> SearchSeriesAsync(
        SeriesParams request,
        CancellationToken cancellationToken)
    {
        var searchResult = await seriesSearchService.SearchAsync(
            new
            {
                size = request.Limit + 1,
                sort = new object[]
                {
                    new { createdAt = "desc" },
                    new { id = "desc" }
                },
                query = BuildQuery(request)
            },
            cancellationToken: cancellationToken);
        var ids = searchResult.Ids.ToList();
        var seriesById = await uow.Series.Query()
            .AsNoTracking()
            .Where(series => ids.Contains(series.Id) && series.DeletedAt == null)
            .ToDictionaryAsync(series => series.Id, cancellationToken);

        return ids.Where(seriesById.ContainsKey).Select(id => seriesById[id]).ToList();
    }

    private async Task<List<SeriesEntity>> ListSeriesFromDatabaseAsync(
        SeriesParams request,
        CancellationToken cancellationToken)
    {
        var query = uow.Series.Query()
            .AsNoTracking()
            .Where(series => series.DeletedAt == null);
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CursorPayload>(cursor);
            var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);
            query = !string.IsNullOrEmpty(request.After)
                ? query.Where(series => series.CreatedAt < createdAt ||
                    series.CreatedAt == createdAt && series.Id < payload.LastId)
                : query.Where(series => series.CreatedAt > createdAt ||
                    series.CreatedAt == createdAt && series.Id > payload.LastId);
        }

        return await query
            .OrderByDescending(series => series.CreatedAt)
            .ThenByDescending(series => series.Id)
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken);
    }

    private static bool HasFilters(SeriesParams request) =>
        !string.IsNullOrWhiteSpace(request.Search) ||
        request.HasIsActive ||
        request.CreatedAtFrom != null ||
        request.CreatedAtTo != null;

    private static Dictionary<string, object?> BuildQuery(SeriesParams request)
    {
        var must = new List<object>();
        var filter = new List<object>();
        var cursorQuery = BuildCursorQuery(request.Before, request.After);
        if (!cursorQuery.ContainsKey("match_all"))
            must.Add(cursorQuery);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            must.Add(ElasticsearchQuery.MultiMatch(
                request.Search.Trim(),
                ["title", "slug", "description"],
                type: "bool_prefix"));
        }
        if (request.HasIsActive)
            filter.Add(ElasticsearchQuery.Term("isActive", request.IsActive));
        if (request.CreatedAtFrom != null || request.CreatedAtTo != null)
        {
            filter.Add(ElasticsearchQuery.Range(
                "createdAt",
                gte: request.CreatedAtFrom?.ToDateTime(),
                lte: request.CreatedAtTo?.ToDateTime()));
        }

        return must.Count == 0 && filter.Count == 0
            ? ElasticsearchQuery.MatchAll()
            : ElasticsearchQuery.Bool(must: must, filter: filter);
    }

    private static Dictionary<string, object?> BuildCursorQuery(string? before, string? after)
    {
        var cursor = !string.IsNullOrEmpty(after) ? after : before;
        if (string.IsNullOrEmpty(cursor))
            return ElasticsearchQuery.MatchAll();

        var payload = CursorHelper.Decode<CursorPayload>(cursor);
        var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);
        var isAfter = !string.IsNullOrEmpty(after);
        return ElasticsearchQuery.Should(
            ElasticsearchQuery.Range("createdAt", gt: isAfter ? null : createdAt, lt: isAfter ? createdAt : null),
            ElasticsearchQuery.Filter(
                ElasticsearchQuery.Term("createdAt", createdAt),
                ElasticsearchQuery.Range("id", gt: isAfter ? null : payload.LastId, lt: isAfter ? payload.LastId : null)));
    }

    private static bool TryDecodeCursor(string cursor)
    {
        try
        {
            CursorHelper.Decode<CursorPayload>(cursor);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
