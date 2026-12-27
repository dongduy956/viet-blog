using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public class category_test(host_post host)
{
    private static string ShortUid() => Guid.NewGuid().ToString("N")[..8];
    private static string UniqueSlug() => $"cat_{ShortUid()}";

    private static CategoryCreation CreateCategory(
        string name,
        string slug,
        string? description,
        long? parentId,
        int sortOrder) => new()
        {
            Name = name,
            Slug = slug,
            Description = description ?? string.Empty,
            ParentId = parentId ?? 0,
            SortOrder = sortOrder
        };

    private static CategoryUpdate UpdateCategory(
        long id,
        string? name,
        string? slug,
        string? description,
        long? parentId,
        int? sortOrder,
        bool? isActive) => new()
        {
            Id = id,
            Name = name ?? string.Empty,
            Slug = slug ?? string.Empty,
            Description = description ?? string.Empty,
            ParentId = parentId ?? 0,
            SortOrder = sortOrder ?? 0,
            IsActive = isActive ?? true
        };

    private static CategoryParams SearchCategory(string? before, string? after, int limit) => new()
    {
        Before = before ?? string.Empty,
        After = after ?? string.Empty,
        Limit = limit
    };

    private static BatchDeletion DeleteManyRequest(IEnumerable<long> ids)
    {
        var request = new BatchDeletion();
        request.Ids.AddRange(ids);
        return request;
    }

    [Fact]
    public async Task create_category_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var slug = UniqueSlug();
        var result = (await service.CreateAsync(
            CreateCategory("Test CategoryEntity", slug, "A test category", null, 0))).ShouldSucceed().Category;

        Assert.NotNull(result);
        Assert.NotEqual(0L, result.Id);
        Assert.Equal("Test CategoryEntity", result.Name);
        Assert.Equal(slug, result.Slug);
        Assert.Equal("A test category", result.Description);
        Assert.True(result.IsActive);
        Assert.Equal(0, result.SortOrder);
        Assert.Equal(0, result.ParentId);
    }

    [Fact]
    public async Task create_category_duplicate_slug_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var slug = UniqueSlug();
        (await service.CreateAsync(CreateCategory("First", slug, null, null, 0))).ShouldSucceed();

        var result = await service.CreateAsync(CreateCategory("Second", slug, null, null, 0));
        result.ShouldFail("Category slug already taken");
    }

    [Fact]
    public async Task create_category_duplicate_name_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();
        var name = $"Duplicate {ShortUid()}";
        (await service.CreateAsync(CreateCategory(name, UniqueSlug(), null, null, 0))).ShouldSucceed();

        var result = await service.CreateAsync(CreateCategory(name, UniqueSlug(), null, null, 0));

        result.ShouldFail("Category name already taken");
    }

    [Fact]
    public async Task create_category_rejects_missing_parent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var result = await service.CreateAsync(CreateCategory(
            $"Missing parent {ShortUid()}", UniqueSlug(), null, long.MaxValue, 0));

        result.ShouldFail("Parent category not found");
    }

    [Fact]
    public async Task get_category_by_id_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var created = (await service.CreateAsync(
            CreateCategory("Get Test", UniqueSlug(), null, null, 0))).ShouldSucceed().Category;

        var result = (await service.GetByIdAsync(
            new CategoryLookup { Id = created.Id })).ShouldSucceed().Category;

        Assert.NotNull(result);
        Assert.Equal(created.Id, result.Id);
        Assert.Equal(created.Name, result.Name);
        Assert.Equal(created.Slug, result.Slug);
    }

    [Fact]
    public async Task get_category_not_found()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var result = await service.GetByIdAsync(new CategoryLookup { Id = 999999L });
        result.ShouldFail("Category not found");
    }

    [Fact]
    public async Task update_category_name_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var created = (await service.CreateAsync(
            CreateCategory("Original", UniqueSlug(), "Original desc", null, 0))).ShouldSucceed().Category;

        var updated = (await service.UpdateAsync(
            UpdateCategory(created.Id, "Updated Name", null, "Updated desc", null, null, null))).ShouldSucceed().Category;

        Assert.Equal("Updated Name", updated.Name);
        Assert.Equal("Updated desc", updated.Description);
        Assert.Equal(created.Slug, updated.Slug);
    }

    [Fact]
    public async Task update_category_slug_duplicate_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var slug1 = UniqueSlug();
        var slug2 = UniqueSlug();

        (await service.CreateAsync(CreateCategory("Cat 1", slug1, null, null, 0))).ShouldSucceed();
        var created2 = (await service.CreateAsync(
            CreateCategory("Cat 2", slug2, null, null, 0))).ShouldSucceed().Category;

        var result = await service.UpdateAsync(
            UpdateCategory(created2.Id, null, slug1, null, null, null, null));
        result.ShouldFail("Category slug already taken");
    }

    [Fact]
    public async Task update_category_toggle_active()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var created = (await service.CreateAsync(
            CreateCategory("Toggle Active", UniqueSlug(), null, null, 0))).ShouldSucceed().Category;
        Assert.True(created.IsActive);

        var updated = (await service.UpdateAsync(
            UpdateCategory(created.Id, null, null, null, null, null, false))).ShouldSucceed().Category;
        Assert.False(updated.IsActive);
    }

    [Fact]
    public async Task update_category_rejects_self_parent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();
        var created = (await service.CreateAsync(CreateCategory(
            $"Self parent {ShortUid()}", UniqueSlug(), null, null, 0))).ShouldSucceed().Category;

        var result = await service.UpdateAsync(
            UpdateCategory(created.Id, null, null, null, created.Id, null, null));

        result.ShouldFail("Category cannot be its own parent");
    }

    [Fact]
    public async Task update_category_rejects_parent_cycle()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();
        var parent = (await service.CreateAsync(CreateCategory(
            $"Cycle parent {ShortUid()}", UniqueSlug(), null, null, 0))).ShouldSucceed().Category;
        var child = (await service.CreateAsync(CreateCategory(
            $"Cycle child {ShortUid()}", UniqueSlug(), null, parent.Id, 0))).ShouldSucceed().Category;

        var result = await service.UpdateAsync(
            UpdateCategory(parent.Id, null, null, null, child.Id, null, null));

        result.ShouldFail("Category parent would create a cycle");
    }

    [Fact]
    public async Task delete_category_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var created = (await service.CreateAsync(
            CreateCategory("To Delete", UniqueSlug(), null, null, 0))).ShouldSucceed().Category;

        var deleted = (await service.DeleteAsync(
            new CategoryLookup { Id = created.Id })).ShouldSucceed();
        Assert.True(deleted.Success);

        var result = await service.GetByIdAsync(new CategoryLookup { Id = created.Id });
        result.ShouldFail("Category not found");
    }

    [Fact]
    public async Task delete_not_found_returns_false()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var result = await service.DeleteAsync(new CategoryLookup { Id = 999999L });
        result.ShouldFail("Category not found");
    }

    [Fact]
    public async Task delete_many_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var c1 = (await service.CreateAsync(CreateCategory("DM1", UniqueSlug(), null, null, 0))).ShouldSucceed().Category;
        var c2 = (await service.CreateAsync(CreateCategory("DM2", UniqueSlug(), null, null, 0))).ShouldSucceed().Category;
        var c3 = (await service.CreateAsync(CreateCategory("DM3", UniqueSlug(), null, null, 0))).ShouldSucceed().Category;

        var ids = new List<long> { c1.Id, c2.Id, c3.Id };
        var deleted = (await service.DeleteManyAsync(DeleteManyRequest(ids))).ShouldSucceed();

        Assert.Equal(3, deleted.DeletedCount);

        foreach (var id in ids)
        {
            var result = await service.GetByIdAsync(new CategoryLookup { Id = id });
            result.ShouldFail("Category not found");
        }
    }

    [Fact]
    public async Task delete_many_not_found_returns_zero()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var result = (await service.DeleteManyAsync(
            DeleteManyRequest([999991L, 999992L]))).ShouldSucceed();
        Assert.Equal(0, result.DeletedCount);
    }

    [Fact]
    public async Task list_categories_paginates_forward()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        (await service.CreateAsync(CreateCategory("LF1", UniqueSlug(), null, null, 100))).ShouldSucceed();
        (await service.CreateAsync(CreateCategory("LF2", UniqueSlug(), null, null, 200))).ShouldSucceed();
        (await service.CreateAsync(CreateCategory("LF3", UniqueSlug(), null, null, 300))).ShouldSucceed();

        var page1 = (await service.ListAsync(SearchCategory(null, null, 2))).ShouldSucceed();
        Assert.NotNull(page1);
        Assert.Equal(2, page1.Categories.Count);
        Assert.Equal(300, page1.Categories[0].SortOrder);
        Assert.Equal(200, page1.Categories[1].SortOrder);
        Assert.NotNull(page1.After);
        Assert.Empty(page1.Before);

        var page2 = (await service.ListAsync(SearchCategory(null, page1.After, 2))).ShouldSucceed();
        Assert.NotNull(page2);
        Assert.NotEmpty(page2.Categories);
        Assert.Equal(100, page2.Categories[0].SortOrder);
        Assert.NotNull(page2.Before);

        // Navigate back to page 1 using Before cursor
        var backToPage1 = (await service.ListAsync(
            SearchCategory(page2.Before, null, 2))).ShouldSucceed();
        Assert.NotNull(backToPage1);
        Assert.Equal(2, backToPage1.Categories.Count);
        Assert.Equal(300, backToPage1.Categories[0].SortOrder);
        Assert.Equal(200, backToPage1.Categories[1].SortOrder);
        Assert.NotNull(backToPage1.After);
    }

    [Fact]
    public async Task list_categories_returns_ordered_by_sort_order_desc()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();

        var c1 = (await service.CreateAsync(
            CreateCategory("OR1", UniqueSlug(), null, null, 50))).ShouldSucceed().Category;
        var c2 = (await service.CreateAsync(
            CreateCategory("OR2", UniqueSlug(), null, null, 60))).ShouldSucceed().Category;

        var result = (await service.ListAsync(SearchCategory(null, null, 10))).ShouldSucceed();
        Assert.NotEmpty(result.Categories);

        var sortOrders = result.Categories.Select(c => c.SortOrder).ToList();
        var idx1 = sortOrders.IndexOf(c1.SortOrder);
        var idx2 = sortOrders.IndexOf(c2.SortOrder);
        Assert.True(idx2 >= 0 && idx1 >= 0);
        Assert.True(idx2 < idx1, "c2 (SortOrder=60) should appear before c1 (SortOrder=50)");
    }
}
