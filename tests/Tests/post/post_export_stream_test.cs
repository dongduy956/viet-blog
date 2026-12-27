using Contracts.Configurations;
using Contracts.Protos.Post;
using Post.Application.Interfaces;
using Post.Infrastructure.Sinks;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public sealed class post_export_stream_test(host_post host)
{
    [Fact]
    public async Task post_export_returns_author_name()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var posts = scope.ServiceProvider.GetRequiredService<IPostService>();
        var search = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        var marker = $"Export author {Guid.NewGuid():N}";
        var post = (await posts.CreateAsync(new PostCreation
        {
            AuthorId = 42,
            Title = marker,
            Slug = $"export-{Guid.NewGuid():N}",
            Content = "Body",
            Status = "published"
        })).ShouldSucceed().Post;
        await search.IndexToElsAsync(await search.GetAggregateDataAsync(
        [
            new PostCdcEvent { PostId = post.Id }
        ]));
        await search.RefreshAsync();

        var catalog = (await posts.ListAsync(new PostParams { Search = marker })).ShouldSucceed();
        Assert.Equal(
            "User 42",
            Assert.Single(catalog.Posts, item => item.Id == post.Id).AuthorName);

        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new PostExportGrpcService.PostExportGrpcServiceClient(channel);
        using var call = client.StreamPosts(
            new PostParams { Search = marker },
            ExportHeaders());
        var rows = new List<PostDto>();
        await foreach (var row in call.ResponseStream.ReadAllAsync())
            rows.Add(row);

        Assert.Equal("User 42", Assert.Single(rows, row => row.Id == post.Id).AuthorName);
    }

    [Fact]
    public async Task series_export_returns_cover_media_name()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var seriesService = scope.ServiceProvider.GetRequiredService<ISeriesService>();
        var search = scope.ServiceProvider.GetRequiredService<ISeriesSearchService>();
        var marker = $"exportseries{Guid.NewGuid():N}";
        var series = (await seriesService.CreateAsync(new SeriesCreation
        {
            Title = marker,
            Slug = $"export-series-{Guid.NewGuid():N}",
            CoverMediaId = 84
        })).ShouldSucceed().Series;
        await search.IndexToElsAsync(await search.GetAggregateDataAsync(
            new SeriesCdcEvent { Id = series.Id }));
        await search.RefreshAsync();

        var catalog = (await seriesService.ListAsync(
            new SeriesParams { Search = marker })).ShouldSucceed();
        Assert.Equal(
            "Media 84",
            Assert.Single(catalog.Series, item => item.Id == series.Id).CoverMediaName);

        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new SeriesExportGrpcService.SeriesExportGrpcServiceClient(channel);
        using var call = client.StreamSeries(
            new SeriesParams { Search = marker },
            ExportHeaders());
        var rows = new List<SeriesProfileMessage>();
        await foreach (var row in call.ResponseStream.ReadAllAsync())
            rows.Add(row);

        var exported = Assert.Single(rows);
        Assert.Equal(series.Id, exported.Id);
        Assert.Equal("Media 84", exported.CoverMediaName);
    }

    [Fact]
    public async Task category_export_searches_elasticsearch_and_returns_parent_name()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var categoryService = scope.ServiceProvider.GetRequiredService<ICategoryService>();
        var search = scope.ServiceProvider.GetRequiredService<ICategorySearchService>();
        var marker = $"exportcategory{Guid.NewGuid():N}";
        var parent = (await categoryService.CreateAsync(new CategoryCreation
        {
            Name = $"{marker} parent",
            Slug = $"export-category-parent-{Guid.NewGuid():N}"
        })).ShouldSucceed().Category;
        var category = (await categoryService.CreateAsync(new CategoryCreation
        {
            Name = $"{marker} child",
            Slug = $"export-category-child-{Guid.NewGuid():N}",
            ParentId = parent.Id
        })).ShouldSucceed().Category;
        await search.IndexToElsAsync(await search.GetAggregateDataAsync(
            new CategoryCdcEvent { Id = parent.Id },
            new CategoryCdcEvent { Id = category.Id }));
        await search.RefreshAsync();

        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new CategoryExportGrpcService.CategoryExportGrpcServiceClient(channel);
        using var call = client.StreamCategories(
            new CategoryParams { Search = marker },
            ExportHeaders());
        var rows = new List<CategoryProfileMessage>();
        await foreach (var row in call.ResponseStream.ReadAllAsync())
            rows.Add(row);

        Assert.Equal(2, rows.Count);
        var exported = Assert.Single(rows, row => row.Id == category.Id);
        Assert.Equal(parent.Id, exported.ParentId);
        Assert.Equal(parent.Name, exported.ParentName);
    }

    [Fact]
    public async Task tag_export_searches_elasticsearch()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var tagService = scope.ServiceProvider.GetRequiredService<ITagService>();
        var search = scope.ServiceProvider.GetRequiredService<ITagSearchService>();
        var marker = $"exporttag{Guid.NewGuid():N}";
        var tag = (await tagService.CreateAsync(new TagCreation
        {
            Name = marker,
            Slug = $"export-tag-{Guid.NewGuid():N}"
        })).ShouldSucceed().Tag;
        await search.IndexToElsAsync(await search.GetAggregateDataAsync(
            new TagCdcEvent { Id = tag.Id }));
        await search.RefreshAsync();

        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new TagExportGrpcService.TagExportGrpcServiceClient(channel);
        using var call = client.StreamTags(
            new TagParams { Search = marker },
            ExportHeaders());
        var rows = new List<TagProfileMessage>();
        await foreach (var row in call.ResponseStream.ReadAllAsync())
            rows.Add(row);

        Assert.Equal(tag.Id, Assert.Single(rows).Id);
    }

    private static Metadata ExportHeaders() =>
        new() { { ExportSourceOptions.KeyHeader, TestSecurityConfiguration.ExportServiceKey } };
}
