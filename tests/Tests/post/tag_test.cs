using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public class tag_test(host_post host)
{
    private static string ShortUid() => Guid.NewGuid().ToString("N")[..8];
    private static string UniqueSlug() => $"tag_{ShortUid()}";

    private static TagCreation CreateTag(string name, string slug, string? description) => new()
    {
        Name = name,
        Slug = slug,
        Description = description ?? string.Empty
    };

    private static TagUpdate UpdateTag(
        long id,
        string? name,
        string? slug,
        string? description,
        bool? isActive) => new()
        {
            Id = id,
            Name = name ?? string.Empty,
            Slug = slug ?? string.Empty,
            Description = description ?? string.Empty,
            IsActive = isActive ?? true
        };

    private static TagParams SearchTag(string? before, string? after, int limit) => new()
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
    public async Task create_tag_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var slug = UniqueSlug();
        var result = (await service.CreateAsync(
            CreateTag("Test TagEntity", slug, "A test tag"))).ShouldSucceed().Tag;

        Assert.NotNull(result);
        Assert.NotEqual(0L, result.Id);
        Assert.Equal("Test TagEntity", result.Name);
        Assert.Equal(slug, result.Slug);
        Assert.Equal("A test tag", result.Description);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task create_tag_duplicate_slug_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var slug = UniqueSlug();
        (await service.CreateAsync(CreateTag("First", slug, null))).ShouldSucceed();

        var result = await service.CreateAsync(CreateTag("Second", slug, null));
        result.ShouldFail("Tag slug already taken");
    }

    [Fact]
    public async Task get_tag_by_id_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var created = (await service.CreateAsync(
            CreateTag("Get Test", UniqueSlug(), null))).ShouldSucceed().Tag;

        var result = (await service.GetByIdAsync(
            new TagLookup { Id = created.Id })).ShouldSucceed().Tag;

        Assert.NotNull(result);
        Assert.Equal(created.Id, result.Id);
        Assert.Equal(created.Name, result.Name);
        Assert.Equal(created.Slug, result.Slug);
    }

    [Fact]
    public async Task get_tag_not_found()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var result = await service.GetByIdAsync(new TagLookup { Id = 999999L });
        result.ShouldFail("Tag not found");
    }

    [Fact]
    public async Task update_tag_name_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var created = (await service.CreateAsync(
            CreateTag("Original", UniqueSlug(), "Original desc"))).ShouldSucceed().Tag;

        var updated = (await service.UpdateAsync(
            UpdateTag(created.Id, "Updated Name", null, "Updated desc", null))).ShouldSucceed().Tag;

        Assert.Equal("Updated Name", updated.Name);
        Assert.Equal("Updated desc", updated.Description);
        Assert.Equal(created.Slug, updated.Slug);
    }

    [Fact]
    public async Task update_tag_slug_duplicate_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var slug1 = UniqueSlug();
        var slug2 = UniqueSlug();

        (await service.CreateAsync(CreateTag("TagEntity 1", slug1, null))).ShouldSucceed();
        var created2 = (await service.CreateAsync(
            CreateTag("TagEntity 2", slug2, null))).ShouldSucceed().Tag;

        var result = await service.UpdateAsync(UpdateTag(created2.Id, null, slug1, null, null));
        result.ShouldFail("Tag slug already taken");
    }

    [Fact]
    public async Task update_tag_toggle_active()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var created = (await service.CreateAsync(
            CreateTag("Toggle Active", UniqueSlug(), null))).ShouldSucceed().Tag;
        Assert.True(created.IsActive);

        var updated = (await service.UpdateAsync(
            UpdateTag(created.Id, null, null, null, false))).ShouldSucceed().Tag;
        Assert.False(updated.IsActive);
    }

    [Fact]
    public async Task delete_tag_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var created = (await service.CreateAsync(
            CreateTag("To Delete", UniqueSlug(), null))).ShouldSucceed().Tag;

        var deleted = (await service.DeleteAsync(
            new TagLookup { Id = created.Id })).ShouldSucceed();
        Assert.True(deleted.Success);

        var result = await service.GetByIdAsync(new TagLookup { Id = created.Id });
        result.ShouldFail("Tag not found");
    }

    [Fact]
    public async Task delete_not_found_returns_false()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var result = await service.DeleteAsync(new TagLookup { Id = 999999L });
        result.ShouldFail("Tag not found");
    }

    [Fact]
    public async Task delete_many_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var t1 = (await service.CreateAsync(CreateTag("DM1", UniqueSlug(), null))).ShouldSucceed().Tag;
        var t2 = (await service.CreateAsync(CreateTag("DM2", UniqueSlug(), null))).ShouldSucceed().Tag;
        var t3 = (await service.CreateAsync(CreateTag("DM3", UniqueSlug(), null))).ShouldSucceed().Tag;

        var ids = new List<long> { t1.Id, t2.Id, t3.Id };
        var deleted = (await service.DeleteManyAsync(DeleteManyRequest(ids))).ShouldSucceed();

        Assert.Equal(3, deleted.DeletedCount);

        foreach (var id in ids)
        {
            var result = await service.GetByIdAsync(new TagLookup { Id = id });
            result.ShouldFail("Tag not found");
        }
    }

    [Fact]
    public async Task delete_many_not_found_returns_zero()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var result = (await service.DeleteManyAsync(
            DeleteManyRequest([999991L, 999992L]))).ShouldSucceed();
        Assert.Equal(0, result.DeletedCount);
    }

    [Fact]
    public async Task list_tags_paginates_forward()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var t1 = (await service.CreateAsync(CreateTag("LF1", UniqueSlug(), null))).ShouldSucceed().Tag;
        var t2 = (await service.CreateAsync(CreateTag("LF2", UniqueSlug(), null))).ShouldSucceed().Tag;
        var t3 = (await service.CreateAsync(CreateTag("LF3", UniqueSlug(), null))).ShouldSucceed().Tag;

        var page1 = (await service.ListAsync(SearchTag(null, null, 2))).ShouldSucceed();
        Assert.NotNull(page1);
        Assert.Equal(2, page1.Tags.Count);
        Assert.Equal(t3.Id, page1.Tags[0].Id);
        Assert.Equal(t2.Id, page1.Tags[1].Id);
        Assert.NotNull(page1.After);
        Assert.Empty(page1.Before);

        var page2 = (await service.ListAsync(SearchTag(null, page1.After, 2))).ShouldSucceed();
        Assert.NotNull(page2);
        Assert.NotEmpty(page2.Tags);
        Assert.Equal(t1.Id, page2.Tags[0].Id);
        Assert.NotNull(page2.Before);

        var backToPage1 = (await service.ListAsync(
            SearchTag(page2.Before, null, 2))).ShouldSucceed();
        Assert.NotNull(backToPage1);
        Assert.Equal(2, backToPage1.Tags.Count);
        Assert.Equal(t3.Id, backToPage1.Tags[0].Id);
        Assert.Equal(t2.Id, backToPage1.Tags[1].Id);
        Assert.NotNull(backToPage1.After);
    }

    [Fact]
    public async Task list_tags_returns_ordered_by_created_at_desc()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();

        var t1 = (await service.CreateAsync(
            CreateTag("OR1", UniqueSlug(), null))).ShouldSucceed().Tag;
        var t2 = (await service.CreateAsync(
            CreateTag("OR2", UniqueSlug(), null))).ShouldSucceed().Tag;

        var result = (await service.ListAsync(SearchTag(null, null, 10))).ShouldSucceed();
        Assert.NotEmpty(result.Tags);

        var ids = result.Tags.Select(t => t.Id).ToList();
        var idx1 = ids.IndexOf(t1.Id);
        var idx2 = ids.IndexOf(t2.Id);
        Assert.True(idx2 >= 0 && idx1 >= 0);
        Assert.True(idx2 < idx1, "t2 (created later) should appear before t1");
    }
}
