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

public class TagService(IPostUnitOfWork uow, ITagSearchService tagSearchService) : ITagService
{
    public async Task<ServiceResult<TagDetail>> GetByIdAsync(
        TagLookup request,
        CancellationToken cancellationToken = default)
    {
        var tag = await uow.Tags.Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.Id && t.DeletedAt == null, cancellationToken);
        return tag == null
            ? ServiceResult<TagDetail>.Failure(ServiceError.NotFound("Tag not found", "tag_not_found"))
            : ServiceResult<TagDetail>.Success(new TagDetail { Tag = ToMessage(tag) });
    }

    public async Task<ServiceResult<TagDetail>> CreateAsync(
        TagCreation request,
        CancellationToken cancellationToken = default)
    {
        if (await uow.Tags.IsSlugTakenAsync(request.Slug, cancellationToken))
            return ServiceResult<TagDetail>.Failure(
                ServiceError.Conflict("Tag slug already taken", "tag_slug_taken", "slug"));

        var tag = new TagEntity
        {
            Name = request.Name,
            Slug = request.Slug,
            Description = string.IsNullOrEmpty(request.Description) ? null : request.Description,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        tag = await uow.Tags.AddAsync(tag, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<TagDetail>.Success(new TagDetail { Tag = ToMessage(tag) });
    }

    public async Task<ServiceResult<TagDetail>> UpdateAsync(
        TagUpdate request,
        CancellationToken cancellationToken = default)
    {
        var tag = await uow.Tags
            .Where(t => t.Id == request.Id && t.DeletedAt == null)
            .FirstOrDefaultAsync(cancellationToken);
        if (tag == null)
            return ServiceResult<TagDetail>.Failure(
                ServiceError.NotFound("Tag not found", "tag_not_found"));

        var slug = string.IsNullOrEmpty(request.Slug) ? null : request.Slug;
        if (slug != null && slug != tag.Slug)
        {
            if (await uow.Tags.IsSlugTakenAsync(slug, cancellationToken))
                return ServiceResult<TagDetail>.Failure(
                    ServiceError.Conflict("Tag slug already taken", "tag_slug_taken", "slug"));
            tag.Slug = slug;
        }
        if (!string.IsNullOrEmpty(request.Name)) tag.Name = request.Name;
        if (!string.IsNullOrEmpty(request.Description)) tag.Description = request.Description;
        tag.IsActive = request.IsActive;

        tag.UpdatedAt = DateTime.UtcNow;
        await uow.Tags.UpdateAsync(tag, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<TagDetail>.Success(new TagDetail { Tag = ToMessage(tag) });
    }

    public async Task<ServiceResult<DeleteTagResult>> DeleteAsync(
        TagLookup request,
        CancellationToken cancellationToken = default)
    {
        var tag = await uow.Tags
            .Where(t => t.Id == request.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (tag == null)
            return ServiceResult<DeleteTagResult>.Failure(
                ServiceError.NotFound("Tag not found", "tag_not_found"));
        tag.DeletedAt = DateTime.UtcNow;
        tag.UpdatedAt = DateTime.UtcNow;
        await uow.Tags.UpdateAsync(tag, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<DeleteTagResult>.Success(new DeleteTagResult { Success = true });
    }

    public async Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default)
    {
        var tags = await uow.Tags.Query()
            .Where(t => request.Ids.Contains(t.Id) && t.DeletedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var tag in tags)
        {
            tag.DeletedAt = DateTime.UtcNow;
            tag.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<BatchDeletionResult>.Success(new BatchDeletionResult
        {
            DeletedCount = tags.Count
        });
    }

    public async Task<ServiceResult<TagCatalog>> ListAsync(
        TagParams request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.After) && !string.IsNullOrEmpty(request.Before))
            return ServiceResult<TagCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<TagCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        request = request.Clone();
        request.Limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);

        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var fetchedRecords = HasFilters(request)
            ? await SearchTagsAsync(request, cancellationToken)
            : await ListTagsFromDatabaseAsync(request, cancellationToken);

        string EncodeTagCursor(TagEntity tag) => CursorHelper.Encode(new CursorPayload
        {
            CreatedAtTicks = tag.CreatedAt.Ticks,
            LastId = tag.Id
        });

        var result = CursorPagination.ProcessPage(fetchedRecords, request.Limit, hasAfter, hasBefore, EncodeTagCursor);

        var response = new TagCatalog
        {
            Before = result.BeforeCursor ?? string.Empty,
            After = result.AfterCursor ?? string.Empty
        };
        response.Tags.AddRange(result.Items.Select(ToMessage));
        return ServiceResult<TagCatalog>.Success(response);
    }

    public async Task<ServiceResult<TagCatalog>> GetPublicAsync(
        TaxonomyQuery request,
        CancellationToken cancellationToken = default)
    {
        var tags = await uow.Tags.Query()
            .AsNoTracking()
            .Where(tag => tag.DeletedAt == null && tag.IsActive)
            .OrderBy(tag => tag.Name)
            .ThenBy(tag => tag.Id)
            .ToListAsync(cancellationToken);
        var response = new TagCatalog();
        response.Tags.AddRange(tags.Select(ToMessage));
        return ServiceResult<TagCatalog>.Success(response);
    }

    public Task<ImportBatchResult> ImportAsync(
        TagImportBatch request,
        CancellationToken cancellationToken = default) =>
        ImportBatchProtocol.ExecuteAsync(
            request,
            request.Context,
            "tags",
            request.Rows.Count,
            uow,
            uow.ImportBatchReceipts,
            (result, token) => ImportRowsAsync(request, result, token),
            cancellationToken);

    private async Task ImportRowsAsync(
        TagImportBatch request,
        ImportBatchResult result,
        CancellationToken cancellationToken)
    {
        var slugs = request.Rows.Select(row => row.Slug.Trim()).Distinct().ToArray();
        var existingTags = await uow.Tags.Query()
            .IgnoreQueryFilters()
            .Where(tag => slugs.Contains(tag.Slug))
            .ToListAsync(cancellationToken);
        var tagsBySlug = existingTags.ToDictionary(tag => tag.Slug, StringComparer.Ordinal);
        var newTags = new List<TagEntity>();

        foreach (var row in request.Rows)
        {
            result.Processed++;
            var name = row.Name.Trim();
            var slug = row.Slug.Trim();
            if (ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "name", name, 100) ||
                ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "slug", slug, 120))
                continue;

            tagsBySlug.TryGetValue(slug, out var tag);
            if (tag?.DeletedAt != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "tag_deleted", "slug",
                    "A deleted tag already uses this slug and cannot be restored by import.");
                continue;
            }

            var now = DateTime.UtcNow;
            if (tag == null)
            {
                tag = new TagEntity
                {
                    Name = name,
                    Slug = slug,
                    Description = string.IsNullOrWhiteSpace(row.Description) ? null : row.Description.Trim(),
                    IsActive = !row.HasIsActive || row.IsActive,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                newTags.Add(tag);
                tagsBySlug.Add(slug, tag);
                result.Created++;
                continue;
            }

            tag.Name = name;
            if (!string.IsNullOrWhiteSpace(row.Description))
                tag.Description = row.Description.Trim();
            if (row.HasIsActive)
                tag.IsActive = row.IsActive;
            tag.UpdatedAt = now;
            result.Updated++;
        }

        if (newTags.Count > 0)
            await uow.Tags.AddRangeAsync(newTags, cancellationToken);
    }

    private static TagProfileMessage ToMessage(TagEntity tag) => new()
    {
        Id = tag.Id,
        Name = tag.Name,
        Slug = tag.Slug,
        Description = tag.Description ?? string.Empty,
        IsActive = tag.IsActive,
        CreatedAt = tag.CreatedAt.ToString("O")
    };

    private async Task<List<TagEntity>> SearchTagsAsync(
        TagParams request,
        CancellationToken cancellationToken)
    {
        var searchResult = await tagSearchService.SearchAsync(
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
        var tagsById = await uow.Tags.Query()
            .AsNoTracking()
            .Where(tag => ids.Contains(tag.Id) && tag.DeletedAt == null)
            .ToDictionaryAsync(tag => tag.Id, cancellationToken);

        return ids.Where(tagsById.ContainsKey).Select(id => tagsById[id]).ToList();
    }

    private async Task<List<TagEntity>> ListTagsFromDatabaseAsync(
        TagParams request,
        CancellationToken cancellationToken)
    {
        var query = uow.Tags.Query()
            .AsNoTracking()
            .Where(tag => tag.DeletedAt == null);
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CursorPayload>(cursor);
            var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);
            query = !string.IsNullOrEmpty(request.After)
                ? query.Where(tag => tag.CreatedAt < createdAt ||
                    tag.CreatedAt == createdAt && tag.Id < payload.LastId)
                : query.Where(tag => tag.CreatedAt > createdAt ||
                    tag.CreatedAt == createdAt && tag.Id > payload.LastId);
        }

        return await query
            .OrderByDescending(tag => tag.CreatedAt)
            .ThenByDescending(tag => tag.Id)
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken);
    }

    private static bool HasFilters(TagParams request) =>
        !string.IsNullOrWhiteSpace(request.Search) ||
        request.HasIsActive ||
        request.CreatedAtFrom != null ||
        request.CreatedAtTo != null;

    private static Dictionary<string, object?> BuildQuery(TagParams request)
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
                ["name", "slug", "description"],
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
