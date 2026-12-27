using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;
using Post.Infrastructure.Sinks.Avro;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("post_api")]
public sealed class taxonomy_search_sink_test(host_post host)
{
    [Fact]
    public async Task aggregate_documents_keep_actions_updates_and_category_parent()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var suffix = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        var parent = new CategoryEntity
        {
            Name = $"Parent {suffix}",
            Slug = $"parent-{suffix}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var category = new CategoryEntity
        {
            Name = $"Category {suffix}",
            Slug = $"category-{suffix}",
            Parent = parent,
            SortOrder = 9,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var tag = new TagEntity
        {
            Name = $"Tag {suffix}",
            Slug = $"tag-{suffix}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var series = new SeriesEntity
        {
            Title = $"Series {suffix}",
            Slug = $"series-{suffix}",
            CoverMediaId = 84,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.AddRange(parent, category, tag, series);
        await db.SaveChangesAsync();

        var categoryResult = Assert.Single(await scope.ServiceProvider
            .GetRequiredService<ICategorySearchService>()
            .GetAggregateDataAsync(new CategoryCdcEvent
            {
                Id = category.Id,
                ActionType = CategoryActionType.Update,
                Updates = [new CategoryUpdateEvent { Field = "Name", Before = "Old", After = category.Name }]
            }));
        Assert.Equal(parent.Id, categoryResult.Value!.ParentId);
        Assert.Equal(parent.Name, categoryResult.Value.ParentName);
        Assert.Equal(CategoryActionType.Update, categoryResult.Value.ActionType);
        Assert.Equal("Name", Assert.Single(categoryResult.Value.Updates).Field);

        var tagResult = Assert.Single(await scope.ServiceProvider
            .GetRequiredService<ITagSearchService>()
            .GetAggregateDataAsync(new TagCdcEvent
            {
                Id = tag.Id,
                ActionType = TagActionType.Create,
                Updates = [new TagUpdateEvent { Field = "Name", After = tag.Name }]
            }));
        Assert.Equal(TagActionType.Create, tagResult.Value!.ActionType);
        Assert.Equal(tag.Name, Assert.Single(tagResult.Value.Updates).After);

        var seriesResult = Assert.Single(await scope.ServiceProvider
            .GetRequiredService<ISeriesSearchService>()
            .GetAggregateDataAsync(new SeriesCdcEvent
            {
                Id = series.Id,
                ActionType = SeriesActionType.Update,
                Updates = [new SeriesUpdateEvent { Field = "CoverMediaId", After = "84" }]
            }));
        Assert.Equal(84, seriesResult.Value!.CoverMediaId);
        Assert.Equal(SeriesActionType.Update, seriesResult.Value.ActionType);
    }

    [Fact]
    public async Task category_parent_update_reindexes_direct_children()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var suffix = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        var parent = new CategoryEntity
        {
            Name = $"Parent {suffix}",
            Slug = $"parent-update-{suffix}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var child = new CategoryEntity
        {
            Name = $"Child {suffix}",
            Slug = $"child-update-{suffix}",
            Parent = parent,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.AddRange(parent, child);
        await db.SaveChangesAsync();

        parent.Name = $"Renamed {suffix}";
        parent.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var documents = (await scope.ServiceProvider
            .GetRequiredService<ICategorySearchService>()
            .GetAggregateDataAsync(new CategoryCdcEvent
            {
                Id = parent.Id,
                ActionType = CategoryActionType.Update
            }))
            .ToDictionary(item => item.Key.Id);

        Assert.Equal(2, documents.Count);
        Assert.Equal(parent.Name, documents[child.Id].Value!.ParentName);
        Assert.Equal(CategoryActionType.Update, documents[child.Id].Value!.ActionType);
    }

    [Fact]
    public async Task category_parent_soft_delete_reindexes_child_and_emits_tombstone()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var suffix = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        var parent = new CategoryEntity
        {
            Name = $"Parent delete {suffix}",
            Slug = $"parent-delete-{suffix}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var child = new CategoryEntity
        {
            Name = $"Child delete {suffix}",
            Slug = $"child-delete-{suffix}",
            Parent = parent,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.AddRange(parent, child);
        await db.SaveChangesAsync();

        parent.DeletedAt = DateTime.UtcNow;
        parent.UpdatedAt = parent.DeletedAt.Value;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var documents = (await scope.ServiceProvider
            .GetRequiredService<ICategorySearchService>()
            .GetAggregateDataAsync(new CategoryCdcEvent
            {
                Id = parent.Id,
                IsDeleted = true,
                ActionType = CategoryActionType.Update
            }))
            .ToDictionary(item => item.Key.Id);

        Assert.Equal(2, documents.Count);
        Assert.Null(documents[parent.Id].Value);
        Assert.Null(documents[child.Id].Value!.ParentName);
    }

    [Fact]
    public async Task category_bulk_index_handles_tombstone_event_and_scroll()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var search = scope.ServiceProvider.GetRequiredService<ICategorySearchService>();
        var firstId = UniqueId();
        var deletedId = UniqueId();
        var eventId = UniqueId();
        await search.IndexToElsAsync(
        [
            IndexedCategory(firstId, "First"),
            IndexedCategory(deletedId, "Delete")
        ]);
        var count = await search.IndexToElsAsync(
        [
            (new EntityKey { Id = deletedId }, null),
            (new EntityKey { Id = eventId }, new CategorySearch
            {
                Id = eventId,
                Name = "Event",
                Slug = "event",
                SortOrder = 0,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.Ticks,
                UpdatedAt = DateTime.UtcNow.Ticks,
                Updates = [],
                ActionType = CategoryActionType.Event
            })
        ]);
        await search.RefreshAsync();

        var result = await search.SearchAsync(
            new { query = ElasticsearchQuery.Ids([firstId, deletedId, eventId]) });
        Assert.Equal(1, count);
        Assert.Equal([firstId], result.Ids);

        var scroll = await search.ScrollAsync(
            new { size = 1, sort = new[] { "_doc" }, query = ElasticsearchQuery.Ids([firstId]) },
            scroll: "2m");
        Assert.Equal([firstId], scroll.Ids);
        if (!string.IsNullOrWhiteSpace(scroll.ScrollId))
            await search.ClearScrollAsync(scroll.ScrollId);
        await search.DisableRefreshAsync();
        await search.EnableRefreshAsync();
    }

    [Fact]
    public async Task tag_bulk_index_handles_tombstone_and_event()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var search = scope.ServiceProvider.GetRequiredService<ITagSearchService>();
        var firstId = UniqueId();
        var deletedId = UniqueId();
        var eventId = UniqueId();
        await search.IndexToElsAsync([IndexedTag(firstId, "First"), IndexedTag(deletedId, "Delete")]);
        var count = await search.IndexToElsAsync(
        [
            (new EntityKey { Id = deletedId }, null),
            (new EntityKey { Id = eventId }, new TagSearch
            {
                Id = eventId,
                Name = "Event",
                Slug = "event",
                IsActive = true,
                CreatedAt = DateTime.UtcNow.Ticks,
                UpdatedAt = DateTime.UtcNow.Ticks,
                Updates = [],
                ActionType = TagActionType.Event
            })
        ]);
        await search.RefreshAsync();

        Assert.Equal(1, count);
        Assert.Equal(
            [firstId],
            (await search.SearchAsync(
                new { query = ElasticsearchQuery.Ids([firstId, deletedId, eventId]) })).Ids);
    }

    [Fact]
    public async Task series_bulk_index_handles_tombstone_and_event()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var search = scope.ServiceProvider.GetRequiredService<ISeriesSearchService>();
        var firstId = UniqueId();
        var deletedId = UniqueId();
        var eventId = UniqueId();
        await search.IndexToElsAsync([IndexedSeries(firstId, "First"), IndexedSeries(deletedId, "Delete")]);
        var count = await search.IndexToElsAsync(
        [
            (new EntityKey { Id = deletedId }, null),
            (new EntityKey { Id = eventId }, new SeriesSearch
            {
                Id = eventId,
                Title = "Event",
                Slug = "event",
                IsActive = true,
                CreatedAt = DateTime.UtcNow.Ticks,
                UpdatedAt = DateTime.UtcNow.Ticks,
                Updates = [],
                ActionType = SeriesActionType.Event
            })
        ]);
        await search.RefreshAsync();

        Assert.Equal(1, count);
        Assert.Equal(
            [firstId],
            (await search.SearchAsync(
                new { query = ElasticsearchQuery.Ids([firstId, deletedId, eventId]) })).Ids);
    }

    [Fact]
    public async Task initial_load_emits_init_documents_and_soft_delete_tombstones()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostDbContext>();
        var suffix = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;
        var activeCategory = new CategoryEntity
        {
            Name = $"Init category {suffix}", Slug = $"init-category-{suffix}",
            IsActive = true, CreatedAt = now, UpdatedAt = now
        };
        var deletedCategory = new CategoryEntity
        {
            Name = $"Deleted category {suffix}", Slug = $"deleted-category-{suffix}",
            IsActive = true, CreatedAt = now, UpdatedAt = now, DeletedAt = now
        };
        var activeTag = new TagEntity
        {
            Name = $"Init tag {suffix}", Slug = $"init-tag-{suffix}",
            IsActive = true, CreatedAt = now, UpdatedAt = now
        };
        var deletedTag = new TagEntity
        {
            Name = $"Deleted tag {suffix}", Slug = $"deleted-tag-{suffix}",
            IsActive = true, CreatedAt = now, UpdatedAt = now, DeletedAt = now
        };
        var activeSeries = new SeriesEntity
        {
            Title = $"Init series {suffix}", Slug = $"init-series-{suffix}",
            IsActive = true, CreatedAt = now, UpdatedAt = now
        };
        var deletedSeries = new SeriesEntity
        {
            Title = $"Deleted series {suffix}", Slug = $"deleted-series-{suffix}",
            IsActive = true, CreatedAt = now, UpdatedAt = now, DeletedAt = now
        };
        db.AddRange(activeCategory, deletedCategory, activeTag, deletedTag, activeSeries, deletedSeries);
        await db.SaveChangesAsync();

        var categories = (await scope.ServiceProvider.GetRequiredService<ICategorySearchService>()
            .GetAggregateDataAsync(null, 1000)).ToDictionary(item => item.Key.Id);
        Assert.Equal(CategoryActionType.Init, categories[activeCategory.Id].Value!.ActionType);
        Assert.Null(categories[deletedCategory.Id].Value);

        var tags = (await scope.ServiceProvider.GetRequiredService<ITagSearchService>()
            .GetAggregateDataAsync(null, 1000)).ToDictionary(item => item.Key.Id);
        Assert.Equal(TagActionType.Init, tags[activeTag.Id].Value!.ActionType);
        Assert.Null(tags[deletedTag.Id].Value);

        var series = (await scope.ServiceProvider.GetRequiredService<ISeriesSearchService>()
            .GetAggregateDataAsync(null, 1000)).ToDictionary(item => item.Key.Id);
        Assert.Equal(SeriesActionType.Init, series[activeSeries.Id].Value!.ActionType);
        Assert.Null(series[deletedSeries.Id].Value);
    }

    private static long UniqueId() => DateTime.UtcNow.Ticks + Random.Shared.Next(1, 100_000);

    private static (EntityKey Key, CategorySearch Value) IndexedCategory(long id, string name) =>
        (new EntityKey { Id = id }, new CategorySearch
        {
            Id = id,
            Name = name,
            Slug = name.ToLowerInvariant(),
            SortOrder = 1,
            IsActive = true,
            CreatedAt = DateTime.UtcNow.Ticks,
            UpdatedAt = DateTime.UtcNow.Ticks,
            Updates = [],
            ActionType = CategoryActionType.Update
        });

    private static (EntityKey Key, TagSearch Value) IndexedTag(long id, string name) =>
        (new EntityKey { Id = id }, new TagSearch
        {
            Id = id,
            Name = name,
            Slug = name.ToLowerInvariant(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow.Ticks,
            UpdatedAt = DateTime.UtcNow.Ticks,
            Updates = [],
            ActionType = TagActionType.Update
        });

    private static (EntityKey Key, SeriesSearch Value) IndexedSeries(long id, string title) =>
        (new EntityKey { Id = id }, new SeriesSearch
        {
            Id = id,
            Title = title,
            Slug = title.ToLowerInvariant(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow.Ticks,
            UpdatedAt = DateTime.UtcNow.Ticks,
            Updates = [],
            ActionType = SeriesActionType.Update
        });
}
