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

public class CategoryService(
    IPostUnitOfWork uow,
    ICategorySearchService categorySearchService) : ICategoryService
{
    public async Task<ServiceResult<CategoryDetail>> GetByIdAsync(
        CategoryLookup request,
        CancellationToken cancellationToken = default)
    {
        var category = await uow.Categories.Query()
            .AsNoTracking()
            .Include(c => c.Parent)
            .FirstOrDefaultAsync(c => c.Id == request.Id && c.DeletedAt == null, cancellationToken);
        return category == null
            ? ServiceResult<CategoryDetail>.Failure(
                ServiceError.NotFound("Category not found", "category_not_found"))
            : ServiceResult<CategoryDetail>.Success(new CategoryDetail
            {
                Category = ToMessage(category)
            });
    }

    public async Task<ServiceResult<CategoryDetail>> CreateAsync(
        CategoryCreation request,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (await uow.Categories.IsNameTakenAsync(name, cancellationToken))
            return ServiceResult<CategoryDetail>.Failure(
                ServiceError.Conflict("Category name already taken", "category_name_taken", "name"));
        if (await uow.Categories.IsSlugTakenAsync(request.Slug, cancellationToken))
            return ServiceResult<CategoryDetail>.Failure(
                ServiceError.Conflict("Category slug already taken", "category_slug_taken", "slug"));

        var parentId = request.ParentId > 0 ? request.ParentId : (long?)null;
        var parentError = await ValidateParentAsync(parentId, null, cancellationToken);
        if (parentError != null)
            return ServiceResult<CategoryDetail>.Failure(parentError);

        var category = new CategoryEntity
        {
            Name = name,
            Slug = request.Slug,
            Description = string.IsNullOrEmpty(request.Description) ? null : request.Description,
            ParentId = parentId,
            SortOrder = checked((int)request.SortOrder),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        category = await uow.Categories.AddAsync(category, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<CategoryDetail>.Success(new CategoryDetail
        {
            Category = ToMessage(category)
        });
    }

    public async Task<ServiceResult<CategoryDetail>> UpdateAsync(
        CategoryUpdate request,
        CancellationToken cancellationToken = default)
    {
        var category = await uow.Categories
            .Where(c => c.Id == request.Id && c.DeletedAt == null)
            .FirstOrDefaultAsync(cancellationToken);
        if (category == null)
            return ServiceResult<CategoryDetail>.Failure(
                ServiceError.NotFound("Category not found", "category_not_found"));

        var name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        if (name != null && name != category.Name)
        {
            var nameTaken = await uow.Categories.Query()
                .AsNoTracking()
                .AnyAsync(
                    item => item.Id != category.Id && item.Name == name && item.DeletedAt == null,
                    cancellationToken);
            if (nameTaken)
                return ServiceResult<CategoryDetail>.Failure(
                    ServiceError.Conflict("Category name already taken", "category_name_taken", "name"));
        }

        var slug = string.IsNullOrEmpty(request.Slug) ? null : request.Slug;
        if (slug != null && slug != category.Slug)
        {
            if (await uow.Categories.IsSlugTakenAsync(slug, cancellationToken))
                return ServiceResult<CategoryDetail>.Failure(
                    ServiceError.Conflict("Category slug already taken", "category_slug_taken", "slug"));
            category.Slug = slug;
        }

        var parentId = request.ParentId > 0 ? request.ParentId : (long?)null;
        var parentError = await ValidateParentAsync(parentId, category.Id, cancellationToken);
        if (parentError != null)
            return ServiceResult<CategoryDetail>.Failure(parentError);

        if (name != null) category.Name = name;
        if (!string.IsNullOrEmpty(request.Description)) category.Description = request.Description;
        category.ParentId = parentId;
        category.SortOrder = checked((int)request.SortOrder);
        category.IsActive = request.IsActive;

        category.UpdatedAt = DateTime.UtcNow;
        await uow.Categories.UpdateAsync(category, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<CategoryDetail>.Success(new CategoryDetail
        {
            Category = ToMessage(category)
        });
    }

    public async Task<ServiceResult<DeleteCategoryResult>> DeleteAsync(
        CategoryLookup request,
        CancellationToken cancellationToken = default)
    {
        var category = await uow.Categories
            .Where(c => c.Id == request.Id && c.DeletedAt == null)
            .FirstOrDefaultAsync(cancellationToken);
        if (category == null)
            return ServiceResult<DeleteCategoryResult>.Failure(
                ServiceError.NotFound("Category not found", "category_not_found"));
        category.DeletedAt = DateTime.UtcNow;
        category.UpdatedAt = DateTime.UtcNow;
        await uow.Categories.UpdateAsync(category, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<DeleteCategoryResult>.Success(new DeleteCategoryResult { Success = true });
    }

    public async Task<ServiceResult<BatchDeletionResult>> DeleteManyAsync(
        BatchDeletion request,
        CancellationToken cancellationToken = default)
    {
        var categories = await uow.Categories.Query()
            .Where(c => request.Ids.Contains(c.Id) && c.DeletedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var category in categories)
        {
            category.DeletedAt = DateTime.UtcNow;
            category.UpdatedAt = DateTime.UtcNow;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return ServiceResult<BatchDeletionResult>.Success(new BatchDeletionResult
        {
            DeletedCount = categories.Count
        });
    }

    public async Task<ServiceResult<CategoryCatalog>> ListAsync(
        CategoryParams request,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(request.After) && !string.IsNullOrEmpty(request.Before))
            return ServiceResult<CategoryCatalog>.Failure(
                ServiceError.Validation("Use either before or after, not both.", "before", "invalid_cursor"));
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor) && !TryDecodeCursor(cursor))
            return ServiceResult<CategoryCatalog>.Failure(
                ServiceError.Validation("Invalid pagination cursor.", "before", "invalid_cursor"));

        request = request.Clone();
        request.Limit = Math.Clamp(request.Limit > 0 ? request.Limit : 20, 1, 100);

        var hasAfter = !string.IsNullOrEmpty(request.After);
        var hasBefore = !string.IsNullOrEmpty(request.Before);
        var fetchedRecords = HasFilters(request)
            ? await SearchCategoriesAsync(request, cancellationToken)
            : await ListCategoriesFromDatabaseAsync(request, cancellationToken);

        string EncodeCategoryCursor(CategoryEntity category) => CursorHelper.Encode(new CategoryPayload
        {
            SortOrder = category.SortOrder,
            LastId = category.Id
        });

        var result = CursorPagination.ProcessPage(fetchedRecords, request.Limit, hasAfter, hasBefore, EncodeCategoryCursor);

        var response = new CategoryCatalog
        {
            Before = result.BeforeCursor ?? string.Empty,
            After = result.AfterCursor ?? string.Empty
        };
        response.Categories.AddRange(result.Items.Select(ToMessage));
        return ServiceResult<CategoryCatalog>.Success(response);
    }

    public async Task<ServiceResult<CategoryCatalog>> GetPublicAsync(
        TaxonomyQuery request,
        CancellationToken cancellationToken = default)
    {
        var categories = await uow.Categories.Query()
            .AsNoTracking()
            .Where(category => category.DeletedAt == null && category.IsActive)
            .OrderByDescending(category => category.SortOrder)
            .ThenByDescending(category => category.Id)
            .ToListAsync(cancellationToken);
        var response = new CategoryCatalog();
        response.Categories.AddRange(categories.Select(ToMessage));
        return ServiceResult<CategoryCatalog>.Success(response);
    }

    public Task<ImportBatchResult> ImportAsync(
        CategoryImportBatch request,
        CancellationToken cancellationToken = default) =>
        ImportBatchProtocol.ExecuteAsync(
            request,
            request.Context,
            "categories",
            request.Rows.Count,
            uow,
            uow.ImportBatchReceipts,
            (result, token) => ImportRowsAsync(request, result, token),
            cancellationToken);

    private async Task ImportRowsAsync(
        CategoryImportBatch request,
        ImportBatchResult result,
        CancellationToken cancellationToken)
    {
        var allCategories = await uow.Categories.Query()
            .IgnoreQueryFilters()
            .ToListAsync(cancellationToken);
        var categoriesBySlug = allCategories.ToDictionary(category => category.Slug, StringComparer.Ordinal);
        var availableBySlug = allCategories
            .Where(category => category.DeletedAt == null)
            .ToDictionary(category => category.Slug, StringComparer.Ordinal);
        var categoriesById = allCategories.ToDictionary(category => category.Id);
        var categoriesByName = allCategories
            .Where(category => category.DeletedAt == null)
            .GroupBy(category => category.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var pending = new List<CategoryImportRow>();
        var newCategories = new List<CategoryEntity>();

        foreach (var row in request.Rows)
        {
            result.Processed++;
            var name = row.Name.Trim();
            var slug = row.Slug.Trim();
            if (ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "name", name, 150) ||
                ImportBatchProtocol.ValidateRequired(result, row.RowNumber, "slug", slug, 180))
                continue;
            if (categoriesBySlug.TryGetValue(slug, out var category) && category.DeletedAt != null)
            {
                ImportBatchProtocol.AddError(result, row.RowNumber, "category_deleted", "slug",
                    "A deleted category already uses this slug and cannot be restored by import.");
                continue;
            }
            pending.Add(row);
        }

        while (pending.Count > 0)
        {
            var madeProgress = false;
            var pendingSlugs = pending.Select(row => row.Slug.Trim()).ToHashSet(StringComparer.Ordinal);
            var firstRowBySlug = pending
                .GroupBy(row => row.Slug.Trim(), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

            foreach (var row in pending.ToArray())
            {
                var slug = row.Slug.Trim();
                if (!ReferenceEquals(firstRowBySlug[slug], row)) continue;

                var name = row.Name.Trim();
                categoriesBySlug.TryGetValue(slug, out var category);
                CategoryEntity? parent = null;
                var parentSlug = row.ParentSlug.Trim();
                if (parentSlug.Length > 0)
                {
                    if (string.Equals(parentSlug, slug, StringComparison.Ordinal))
                    {
                        ImportBatchProtocol.AddError(result, row.RowNumber, "category_self_parent", "parent_slug",
                            "Category cannot be its own parent.");
                        pending.Remove(row);
                        madeProgress = true;
                        continue;
                    }
                    if (!availableBySlug.TryGetValue(parentSlug, out parent))
                    {
                        if (pendingSlugs.Contains(parentSlug)) continue;
                        ImportBatchProtocol.AddError(result, row.RowNumber, "parent_category_not_found",
                            "parent_slug", $"Parent category '{parentSlug}' was not found.");
                        pending.Remove(row);
                        madeProgress = true;
                        continue;
                    }
                }
                else if (category?.ParentId is > 0)
                {
                    categoriesById.TryGetValue(category.ParentId.Value, out parent);
                }

                if (categoriesByName.TryGetValue(name, out var nameOwner) && !ReferenceEquals(nameOwner, category))
                {
                    ImportBatchProtocol.AddError(result, row.RowNumber, "category_name_taken", "name",
                        "Category name already taken.");
                    pending.Remove(row);
                    madeProgress = true;
                    continue;
                }
                if (parent != null && WouldCreateCycle(category, parent, categoriesById))
                {
                    ImportBatchProtocol.AddError(result, row.RowNumber, "category_parent_cycle", "parent_slug",
                        "Category parent would create a cycle.");
                    pending.Remove(row);
                    madeProgress = true;
                    continue;
                }

                var now = DateTime.UtcNow;
                if (category == null)
                {
                    category = new CategoryEntity
                    {
                        Name = name,
                        Slug = slug,
                        Description = string.IsNullOrWhiteSpace(row.Description) ? null : row.Description.Trim(),
                        SortOrder = row.HasSortOrder ? row.SortOrder : 0,
                        IsActive = !row.HasIsActive || row.IsActive,
                        Parent = parent,
                        ParentId = parent?.Id > 0 ? parent.Id : null,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    newCategories.Add(category);
                    categoriesBySlug.Add(slug, category);
                    availableBySlug.Add(slug, category);
                    categoriesByName.Add(name, category);
                    result.Created++;
                }
                else
                {
                    if (!string.Equals(category.Name, name, StringComparison.Ordinal))
                    {
                        categoriesByName.Remove(category.Name);
                        category.Name = name;
                        categoriesByName[name] = category;
                    }
                    if (!string.IsNullOrWhiteSpace(row.Description))
                        category.Description = row.Description.Trim();
                    if (parentSlug.Length > 0)
                    {
                        category.Parent = parent;
                        category.ParentId = parent?.Id > 0 ? parent.Id : null;
                    }
                    if (row.HasSortOrder)
                        category.SortOrder = row.SortOrder;
                    if (row.HasIsActive)
                        category.IsActive = row.IsActive;
                    category.UpdatedAt = now;
                    result.Updated++;
                }

                if (category.Id > 0)
                    categoriesById[category.Id] = category;
                pending.Remove(row);
                madeProgress = true;
            }

            if (madeProgress) continue;
            foreach (var row in pending)
                ImportBatchProtocol.AddError(result, row.RowNumber, "category_parent_cycle", "parent_slug",
                    "Category parent hierarchy contains a cycle.");
            pending.Clear();
        }

        if (newCategories.Count > 0)
            await uow.Categories.AddRangeAsync(newCategories, cancellationToken);
    }

    private static bool WouldCreateCycle(
        CategoryEntity? category,
        CategoryEntity parent,
        IReadOnlyDictionary<long, CategoryEntity> categoriesById)
    {
        var visited = new HashSet<CategoryEntity>(ReferenceEqualityComparer.Instance);
        CategoryEntity? current = parent;
        while (current != null)
        {
            if (ReferenceEquals(current, category) ||
                category?.Id > 0 && current.Id == category.Id)
                return true;
            if (!visited.Add(current)) return true;
            current = current.Parent ??
                (current.ParentId is > 0 && categoriesById.TryGetValue(current.ParentId.Value, out var next)
                    ? next
                    : null);
        }
        return false;
    }

    private async Task<ServiceError?> ValidateParentAsync(
        long? parentId,
        long? categoryId,
        CancellationToken cancellationToken)
    {
        if (!parentId.HasValue)
            return null;
        if (categoryId.HasValue && parentId.Value == categoryId.Value)
            return ServiceError.Validation(
                "Category cannot be its own parent", "parentId", "category_self_parent");

        var parentLinks = await uow.Categories.Query()
            .AsNoTracking()
            .Where(category => category.DeletedAt == null)
            .Select(category => new { category.Id, category.ParentId })
            .ToDictionaryAsync(category => category.Id, category => category.ParentId, cancellationToken);
        if (!parentLinks.ContainsKey(parentId.Value))
            return ServiceError.Validation(
                "Parent category not found", "parentId", "parent_category_not_found");

        var visited = new HashSet<long>();
        var currentId = parentId;
        while (currentId.HasValue)
        {
            if (categoryId.HasValue && currentId.Value == categoryId.Value)
                return ServiceError.Validation(
                    "Category parent would create a cycle", "parentId", "category_parent_cycle");
            if (!visited.Add(currentId.Value))
                return ServiceError.Validation(
                    "Category parent hierarchy contains a cycle", "parentId", "category_parent_cycle");
            if (!parentLinks.TryGetValue(currentId.Value, out var nextParentId))
                return ServiceError.Validation(
                    "Parent category not found", "parentId", "parent_category_not_found");

            currentId = nextParentId;
        }

        return null;
    }

    private static CategoryProfileMessage ToMessage(CategoryEntity category) => new()
    {
        Id = category.Id,
        Name = category.Name,
        Slug = category.Slug,
        Description = category.Description ?? string.Empty,
        ParentId = category.ParentId ?? 0,
        ParentName = category.Parent?.Name ?? string.Empty,
        SortOrder = category.SortOrder,
        IsActive = category.IsActive,
        CreatedAt = category.CreatedAt.ToString("O")
    };

    private async Task<List<CategoryEntity>> SearchCategoriesAsync(
        CategoryParams request,
        CancellationToken cancellationToken)
    {
        var searchResult = await categorySearchService.SearchAsync(
            new
            {
                size = request.Limit + 1,
                sort = new object[]
                {
                    new { sortOrder = "desc" },
                    new { id = "desc" }
                },
                query = BuildQuery(request)
            },
            cancellationToken: cancellationToken);
        var ids = searchResult.Ids.ToList();
        var categoriesById = await uow.Categories.Query()
            .AsNoTracking()
            .Include(category => category.Parent)
            .Where(category => ids.Contains(category.Id) && category.DeletedAt == null)
            .ToDictionaryAsync(category => category.Id, cancellationToken);

        return ids.Where(categoriesById.ContainsKey).Select(id => categoriesById[id]).ToList();
    }

    private async Task<List<CategoryEntity>> ListCategoriesFromDatabaseAsync(
        CategoryParams request,
        CancellationToken cancellationToken)
    {
        var query = uow.Categories.Query()
            .AsNoTracking()
            .Include(category => category.Parent)
            .Where(category => category.DeletedAt == null);
        var cursor = !string.IsNullOrEmpty(request.After) ? request.After : request.Before;
        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CategoryPayload>(cursor);
            query = !string.IsNullOrEmpty(request.After)
                ? query.Where(category => category.SortOrder < payload.SortOrder ||
                    category.SortOrder == payload.SortOrder && category.Id < payload.LastId)
                : query.Where(category => category.SortOrder > payload.SortOrder ||
                    category.SortOrder == payload.SortOrder && category.Id > payload.LastId);
        }

        return await query
            .OrderByDescending(category => category.SortOrder)
            .ThenByDescending(category => category.Id)
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken);
    }

    private static bool HasFilters(CategoryParams request) =>
        !string.IsNullOrWhiteSpace(request.Search) ||
        request.HasIsActive ||
        request.CreatedAtFrom != null ||
        request.CreatedAtTo != null;

    private static Dictionary<string, object?> BuildQuery(CategoryParams request)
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

        var payload = CursorHelper.Decode<CategoryPayload>(cursor);
        var isAfter = !string.IsNullOrEmpty(after);
        return ElasticsearchQuery.Should(
            ElasticsearchQuery.Range(
                "sortOrder",
                gt: isAfter ? null : payload.SortOrder,
                lt: isAfter ? payload.SortOrder : null),
            ElasticsearchQuery.Filter(
                ElasticsearchQuery.Term("sortOrder", payload.SortOrder),
                ElasticsearchQuery.Range("id", gt: isAfter ? null : payload.LastId, lt: isAfter ? payload.LastId : null)));
    }

    private static bool TryDecodeCursor(string cursor)
    {
        try
        {
            CursorHelper.Decode<CategoryPayload>(cursor);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
