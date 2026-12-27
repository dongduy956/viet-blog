using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public class series_test(host_post host)
{
    private static string ShortUid() => Guid.NewGuid().ToString("N")[..8];
    private static string UniqueSlug() => $"series_{ShortUid()}";

    private static SeriesCreation CreateSeries(
        string title,
        string slug,
        string? description,
        long? coverMediaId) => new()
        {
            Title = title,
            Slug = slug,
            Description = description ?? string.Empty,
            CoverMediaId = coverMediaId ?? 0
        };

    private static SeriesUpdate UpdateSeries(
        long id,
        string? title,
        string? slug,
        string? description,
        long? coverMediaId,
        bool? isActive) => new()
        {
            Id = id,
            Title = title ?? string.Empty,
            Slug = slug ?? string.Empty,
            Description = description ?? string.Empty,
            CoverMediaId = coverMediaId ?? 0,
            IsActive = isActive ?? true
        };

    private static SeriesParams SearchSeries(string? before, string? after, int limit) => new()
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
    public async Task create_series_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var slug = UniqueSlug();
        var result = (await service.CreateAsync(
            CreateSeries("Test SeriesEntity", slug, "A test series", null))).ShouldSucceed().Series;

        Assert.NotNull(result);
        Assert.NotEqual(0L, result.Id);
        Assert.Equal("Test SeriesEntity", result.Title);
        Assert.Equal(slug, result.Slug);
        Assert.Equal("A test series", result.Description);
        Assert.True(result.IsActive);
        Assert.Equal(0, result.CoverMediaId);
    }

    [Fact]
    public async Task create_series_duplicate_slug_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var slug = UniqueSlug();
        (await service.CreateAsync(CreateSeries("First", slug, null, null))).ShouldSucceed();

        var result = await service.CreateAsync(CreateSeries("Second", slug, null, null));
        result.ShouldFail("Series slug already taken");
    }

    [Fact]
    public async Task get_series_by_id_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var created = (await service.CreateAsync(
            CreateSeries("Get Test", UniqueSlug(), null, null))).ShouldSucceed().Series;

        var result = (await service.GetByIdAsync(
            new SeriesLookup { Id = created.Id })).ShouldSucceed().Series;

        Assert.NotNull(result);
        Assert.Equal(created.Id, result.Id);
        Assert.Equal(created.Title, result.Title);
        Assert.Equal(created.Slug, result.Slug);
    }

    [Fact]
    public async Task get_series_not_found()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var result = await service.GetByIdAsync(new SeriesLookup { Id = 999999L });
        result.ShouldFail("Series not found");
    }

    [Fact]
    public async Task update_series_title_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var created = (await service.CreateAsync(
            CreateSeries("Original", UniqueSlug(), "Original desc", null))).ShouldSucceed().Series;

        var updated = (await service.UpdateAsync(
            UpdateSeries(created.Id, "Updated Title", null, "Updated desc", null, null))).ShouldSucceed().Series;

        Assert.Equal("Updated Title", updated.Title);
        Assert.Equal("Updated desc", updated.Description);
        Assert.Equal(created.Slug, updated.Slug);
    }

    [Fact]
    public async Task update_series_slug_duplicate_throws()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var slug1 = UniqueSlug();
        var slug2 = UniqueSlug();

        (await service.CreateAsync(CreateSeries("SeriesEntity 1", slug1, null, null))).ShouldSucceed();
        var created2 = (await service.CreateAsync(
            CreateSeries("SeriesEntity 2", slug2, null, null))).ShouldSucceed().Series;

        var result = await service.UpdateAsync(UpdateSeries(created2.Id, null, slug1, null, null, null));
        result.ShouldFail("Series slug already taken");
    }

    [Fact]
    public async Task update_series_toggle_active()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var created = (await service.CreateAsync(
            CreateSeries("Toggle Active", UniqueSlug(), null, null))).ShouldSucceed().Series;
        Assert.True(created.IsActive);

        var updated = (await service.UpdateAsync(
            UpdateSeries(created.Id, null, null, null, null, false))).ShouldSucceed().Series;
        Assert.False(updated.IsActive);
    }

    [Fact]
    public async Task delete_series_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var created = (await service.CreateAsync(
            CreateSeries("To Delete", UniqueSlug(), null, null))).ShouldSucceed().Series;

        var deleted = (await service.DeleteAsync(
            new SeriesLookup { Id = created.Id })).ShouldSucceed();
        Assert.True(deleted.Success);

        var result = await service.GetByIdAsync(new SeriesLookup { Id = created.Id });
        result.ShouldFail("Series not found");
    }

    [Fact]
    public async Task delete_not_found_returns_false()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var result = await service.DeleteAsync(new SeriesLookup { Id = 999999L });
        result.ShouldFail("Series not found");
    }

    [Fact]
    public async Task delete_many_success()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var s1 = (await service.CreateAsync(CreateSeries("DM1", UniqueSlug(), null, null))).ShouldSucceed().Series;
        var s2 = (await service.CreateAsync(CreateSeries("DM2", UniqueSlug(), null, null))).ShouldSucceed().Series;
        var s3 = (await service.CreateAsync(CreateSeries("DM3", UniqueSlug(), null, null))).ShouldSucceed().Series;

        var ids = new List<long> { s1.Id, s2.Id, s3.Id };
        var deleted = (await service.DeleteManyAsync(DeleteManyRequest(ids))).ShouldSucceed();

        Assert.Equal(3, deleted.DeletedCount);

        foreach (var id in ids)
        {
            var result = await service.GetByIdAsync(new SeriesLookup { Id = id });
            result.ShouldFail("Series not found");
        }
    }

    [Fact]
    public async Task delete_many_not_found_returns_zero()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var result = (await service.DeleteManyAsync(
            DeleteManyRequest([999991L, 999992L]))).ShouldSucceed();
        Assert.Equal(0, result.DeletedCount);
    }

    [Fact]
    public async Task list_series_paginates_forward()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var s1 = (await service.CreateAsync(CreateSeries("LF1", UniqueSlug(), null, null))).ShouldSucceed().Series;
        var s2 = (await service.CreateAsync(CreateSeries("LF2", UniqueSlug(), null, null))).ShouldSucceed().Series;
        var s3 = (await service.CreateAsync(CreateSeries("LF3", UniqueSlug(), null, null))).ShouldSucceed().Series;

        var page1 = (await service.ListAsync(SearchSeries(null, null, 2))).ShouldSucceed();
        Assert.NotNull(page1);
        Assert.Equal(2, page1.Series.Count);
        Assert.Equal(s3.Id, page1.Series[0].Id);
        Assert.Equal(s2.Id, page1.Series[1].Id);
        Assert.NotNull(page1.After);
        Assert.Empty(page1.Before);

        var page2 = (await service.ListAsync(SearchSeries(null, page1.After, 2))).ShouldSucceed();
        Assert.NotNull(page2);
        Assert.NotEmpty(page2.Series);
        Assert.Equal(s1.Id, page2.Series[0].Id);
        Assert.NotNull(page2.Before);

        // Navigate back to page 1 using Before cursor
        var backToPage1 = (await service.ListAsync(
            SearchSeries(page2.Before, null, 2))).ShouldSucceed();
        Assert.NotNull(backToPage1);
        Assert.Equal(2, backToPage1.Series.Count);
        Assert.Equal(s3.Id, backToPage1.Series[0].Id);
        Assert.Equal(s2.Id, backToPage1.Series[1].Id);
        Assert.NotNull(backToPage1.After);
    }

    [Fact]
    public async Task list_series_returns_ordered_by_created_at_desc()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();

        var s1 = (await service.CreateAsync(
            CreateSeries("OR1", UniqueSlug(), null, null))).ShouldSucceed().Series;
        var s2 = (await service.CreateAsync(
            CreateSeries("OR2", UniqueSlug(), null, null))).ShouldSucceed().Series;

        var result = (await service.ListAsync(SearchSeries(null, null, 10))).ShouldSucceed();
        Assert.NotEmpty(result.Series);

        var ids = result.Series.Select(s => s.Id).ToList();
        var idx1 = ids.IndexOf(s1.Id);
        var idx2 = ids.IndexOf(s2.Id);
        Assert.True(idx2 >= 0 && idx1 >= 0);
        Assert.True(idx2 < idx1, "s2 (created later) should appear before s1");
    }
}
