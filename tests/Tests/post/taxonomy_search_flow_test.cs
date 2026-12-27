using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Post.Infrastructure.Sinks;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public sealed class taxonomy_search_flow_test(host_post host)
{
    [Fact]
    public async Task category_search_uses_elasticsearch_filters_and_keeps_parent_data()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ICategoryService>();
        var search = scope.ServiceProvider.GetRequiredService<ICategorySearchService>();
        var marker = $"elscategory{Guid.NewGuid():N}";
        var parent = (await service.CreateAsync(new CategoryCreation
        {
            Name = $"{marker} parent",
            Slug = $"category-parent-{Guid.NewGuid():N}",
            SortOrder = 10
        })).ShouldSucceed().Category;
        var child = (await service.CreateAsync(new CategoryCreation
        {
            Name = $"{marker} child",
            Slug = $"category-child-{Guid.NewGuid():N}",
            ParentId = parent.Id,
            SortOrder = 20
        })).ShouldSucceed().Category;
        (await service.UpdateAsync(new CategoryUpdate
        {
            Id = child.Id,
            ParentId = parent.Id,
            SortOrder = 20,
            IsActive = false
        })).ShouldSucceed();

        var filters = new CategoryParams
        {
            Search = marker,
            IsActive = false,
            CreatedAtFrom = Timestamp.FromDateTime(DateTime.UtcNow.AddMinutes(-2)),
            Limit = 10
        };
        Assert.Empty((await service.ListAsync(filters)).ShouldSucceed().Categories);

        await IndexAsync(search, parent.Id, child.Id);
        var result = (await service.ListAsync(filters)).ShouldSucceed();
        var category = Assert.Single(result.Categories);
        Assert.Equal(child.Id, category.Id);
        Assert.Equal(parent.Id, category.ParentId);
        Assert.Equal(parent.Name, category.ParentName);
    }

    [Fact]
    public async Task tag_search_uses_elasticsearch_and_paginates_filtered_results()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ITagService>();
        var search = scope.ServiceProvider.GetRequiredService<ITagSearchService>();
        var marker = $"elstag{Guid.NewGuid():N}";
        var tags = new List<TagProfileMessage>();
        for (var index = 0; index < 3; index++)
        {
            var tag = (await service.CreateAsync(new TagCreation
            {
                Name = $"{marker} {index}",
                Slug = $"tag-search-{Guid.NewGuid():N}"
            })).ShouldSucceed().Tag;
            tags.Add((await service.UpdateAsync(new TagUpdate
            {
                Id = tag.Id,
                IsActive = false
            })).ShouldSucceed().Tag);
            await Task.Delay(5);
        }

        var filters = new TagParams
        {
            Search = marker,
            IsActive = false,
            CreatedAtFrom = Timestamp.FromDateTime(DateTime.UtcNow.AddMinutes(-2)),
            CreatedAtTo = Timestamp.FromDateTime(DateTime.UtcNow.AddMinutes(2)),
            Limit = 2
        };
        Assert.Empty((await service.ListAsync(filters)).ShouldSucceed().Tags);

        await IndexAsync(search, tags.Select(tag => tag.Id).ToArray());
        var page1 = (await service.ListAsync(filters)).ShouldSucceed();
        Assert.Equal(2, page1.Tags.Count);
        Assert.NotEmpty(page1.After);

        filters.After = page1.After;
        var page2 = (await service.ListAsync(filters)).ShouldSucceed();
        Assert.Single(page2.Tags);
        Assert.Equal(
            tags.Select(tag => tag.Id).OrderBy(id => id),
            page1.Tags.Concat(page2.Tags).Select(tag => tag.Id).OrderBy(id => id));

        filters.After = string.Empty;
        filters.Before = page2.Before;
        var previousPage = (await service.ListAsync(filters)).ShouldSucceed();
        Assert.Equal(page1.Tags.Select(tag => tag.Id), previousPage.Tags.Select(tag => tag.Id));
    }

    [Fact]
    public async Task series_search_uses_elasticsearch_filters_and_resolves_cover_name()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ISeriesService>();
        var search = scope.ServiceProvider.GetRequiredService<ISeriesSearchService>();
        var marker = $"elsseries{Guid.NewGuid():N}";
        var series = (await service.CreateAsync(new SeriesCreation
        {
            Title = marker,
            Slug = $"series-search-{Guid.NewGuid():N}",
            CoverMediaId = 84
        })).ShouldSucceed().Series;
        (await service.UpdateAsync(new SeriesUpdate
        {
            Id = series.Id,
            CoverMediaId = 84,
            IsActive = false
        })).ShouldSucceed();

        var filters = new SeriesParams
        {
            Search = marker,
            IsActive = false,
            CreatedAtTo = Timestamp.FromDateTime(DateTime.UtcNow.AddMinutes(2)),
            Limit = 10
        };
        Assert.Empty((await service.ListAsync(filters)).ShouldSucceed().Series);

        await IndexAsync(search, series.Id);
        var result = (await service.ListAsync(filters)).ShouldSucceed();
        var item = Assert.Single(result.Series);
        Assert.Equal(series.Id, item.Id);
        Assert.Equal("Media 84", item.CoverMediaName);
    }

    private static async Task IndexAsync(ICategorySearchService search, params long[] ids)
    {
        await search.IndexToElsAsync(await search.GetAggregateDataAsync(
            ids.Select(id => new CategoryCdcEvent { Id = id }).ToArray()));
        await search.RefreshAsync();
    }

    private static async Task IndexAsync(ITagSearchService search, params long[] ids)
    {
        await search.IndexToElsAsync(await search.GetAggregateDataAsync(
            ids.Select(id => new TagCdcEvent { Id = id }).ToArray()));
        await search.RefreshAsync();
    }

    private static async Task IndexAsync(ISeriesSearchService search, params long[] ids)
    {
        await search.IndexToElsAsync(await search.GetAggregateDataAsync(
            ids.Select(id => new SeriesCdcEvent { Id = id }).ToArray()));
        await search.RefreshAsync();
    }
}
