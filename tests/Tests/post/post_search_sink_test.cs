using Elasticsearch;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;
using Microsoft.Extensions.DependencyInjection;
using PostEntity = Post.Domain.Entities.PostEntity;

namespace Tests;

[Collection("post_api")]
public class post_search_sink_test(host_post host)
{
    [Fact]
    public async Task related_entity_change_rebuilds_associated_post()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var now = DateTime.UtcNow;
        var category = new CategoryEntity { Name = $"Category {suffix}", Slug = $"category-{suffix}", CreatedAt = now, UpdatedAt = now };
        var tag = new TagEntity { Name = $"TagEntity {suffix}", Slug = $"tag-{suffix}", CreatedAt = now, UpdatedAt = now };
        var series = new SeriesEntity { Title = $"Series {suffix}", Slug = $"series-{suffix}", CreatedAt = now, UpdatedAt = now };
        var post = new PostEntity
        {
            AuthorId = 1,
            Category = category,
            Title = $"PostEntity {suffix}",
            Slug = $"post-{suffix}",
            Content = "content",
            Status = "published",
            ViewCount = 42,
            ReadingTimeMinutes = 7,
            CreatedAt = now,
            UpdatedAt = now,
            Tags = [tag],
            Series = [series]
        };
        db.Posts.Add(post);
        await db.SaveChangesAsync();

        var aggregate = (await service.GetAggregateDataAsync(
            new PostCdcEvent { CategoryId = category.Id },
            new PostCdcEvent { TagId = tag.Id },
            new PostCdcEvent { SeriesId = series.Id })).ToArray();

        var document = Assert.Single(aggregate);
        Assert.Equal(post.Id, document.Key.Id);
        Assert.NotNull(document.Value);
        Assert.Equal(category.Id, document.Value.CategoryId);
        Assert.Equal([tag.Id], document.Value.TagIds);
        Assert.Equal([series.Id], document.Value.SeriesIds);
        Assert.Equal(42, document.Value.ViewCount);
        Assert.Equal(7, document.Value.ReadingTimeMinutes);
    }

    [Fact]
    public async Task indexed_post_can_be_found_by_id()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var post = new PostEntity
        {
            AuthorId = 1,
            Title = $"Indexed PostEntity {suffix}",
            Slug = $"indexed-post-{suffix}",
            Content = "content",
            Status = "published",
            ReadingTimeMinutes = 3,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Posts.Add(post);
        await db.SaveChangesAsync();
        var aggregate = await service.GetAggregateDataAsync(new PostCdcEvent { PostId = post.Id });
        await service.IndexToElsAsync(aggregate);
        await service.RefreshAsync();

        var result = await service.SearchAsync(new { query = ElasticsearchQuery.Ids([post.Id]) });

        Assert.Equal([post.Id], result.Ids);
    }
}
