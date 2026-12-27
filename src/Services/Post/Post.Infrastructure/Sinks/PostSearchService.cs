using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Post.Infrastructure.Sinks;

public sealed class PostSearchService(PostDbContext dbContext, IElasticsearchClient elasticsearchClient, IConfiguration configuration)
    : IPostSearchService
{
    private static readonly object IndexDefinition = ElasticsearchIndexDefinition.Create(new Dictionary<string, object?>
    {
        ["id"] = ElasticsearchFields.Long(),
        ["authorId"] = ElasticsearchFields.Long(),
        ["categoryId"] = ElasticsearchFields.Long(),
        ["categoryName"] = ElasticsearchFields.Text(),
        ["categoryIds"] = ElasticsearchFields.Long(),
        ["categorySlugs"] = ElasticsearchFields.Keyword(ignoreAbove: null),
        ["title"] = ElasticsearchFields.Text(ElasticsearchAnalysis.PrefixLongAnalyzer, ElasticsearchAnalysis.SearchFoldingAnalyzer),
        ["slug"] = ElasticsearchFields.Keyword(ignoreAbove: null),
        ["summary"] = ElasticsearchFields.Text(),
        ["status"] = ElasticsearchFields.Keyword(),
        ["viewCount"] = ElasticsearchFields.Long(),
        ["readingTimeMinutes"] = ElasticsearchFields.Integer(),
        ["isFeatured"] = ElasticsearchFields.Boolean(),
        ["tagIds"] = ElasticsearchFields.Long(),
        ["tagNames"] = ElasticsearchFields.Text(),
        ["tagSlugs"] = ElasticsearchFields.Keyword(ignoreAbove: null),
        ["tagNamesExact"] = ElasticsearchFields.Keyword(ignoreAbove: null),
        ["seriesIds"] = ElasticsearchFields.Long(),
        ["seriesTitles"] = ElasticsearchFields.Text(),
        ["publishedAt"] = ElasticsearchFields.Date(),
        ["createdAt"] = ElasticsearchFields.Date(),
        ["updatedAt"] = ElasticsearchFields.Date(),
        ["savedBy"] = ElasticsearchFields.Nested(new Dictionary<string, object?>
        {
            ["userId"] = ElasticsearchFields.Long(),
            ["savedAt"] = ElasticsearchFields.Date()
        }),
        ["viewedBy"] = ElasticsearchFields.Nested(new Dictionary<string, object?>
        {
            ["userId"] = ElasticsearchFields.Long(),
            ["viewedAt"] = ElasticsearchFields.Date(),
            ["readingProgress"] = ElasticsearchFields.Integer()
        })
    });
    private readonly string indexName = configuration["PostSearch:Index"] ?? "posts";

    public Task EnsureCreatedAsync(CancellationToken cancellationToken = default) => elasticsearchClient.EnsureCreatedAsync(indexName, IndexDefinition, cancellationToken);
    public Task EnsureDeletedAsync(CancellationToken cancellationToken = default) => elasticsearchClient.EnsureDeletedAsync(indexName, cancellationToken);
    public Task RefreshAsync(CancellationToken cancellationToken = default) => elasticsearchClient.RefreshAsync(indexName, cancellationToken);
    public Task<ElasticsearchSearchResult> SearchAsync(object body, object? routing = null, CancellationToken cancellationToken = default) =>
        elasticsearchClient.SearchAsync(indexName, body, routing, cancellationToken);

    public async Task<IEnumerable<(EntityKey Key, PostSearch? Value)>> GetAggregateDataAsync(long? sinceId, int size)
    {
        var events = await dbContext.Posts.IgnoreQueryFilters().AsNoTracking()
            .Where(post => sinceId == null || post.Id < sinceId).OrderByDescending(post => post.Id).Take(size)
            .Select(post => new PostCdcEvent { PostId = post.Id, IsDeleted = post.DeletedAt != null }).ToArrayAsync();
        return await EnrichAsync(events).ToArrayAsync();
    }

    public async Task<IEnumerable<(EntityKey Key, PostSearch? Value)>> GetAggregateDataAsync(params PostCdcEvent[] events) => await EnrichAsync(events).ToArrayAsync();

    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, PostSearch? Value)> data)
    {
        var operations = data.Select(item => item.Value is null
            ? ElasticsearchBulkOperation.Delete(indexName, item.Key.Id)
            : ElasticsearchBulkOperation.IndexDocument(indexName, item.Value.Id, new
            {
                id = item.Value.Id,
                authorId = item.Value.AuthorId,
                categoryId = item.Value.CategoryId,
                categoryName = item.Value.CategoryName,
                categoryIds = item.Value.CategoryIds,
                categorySlugs = item.Value.CategorySlugs,
                title = item.Value.Title,
                slug = item.Value.Slug,
                summary = item.Value.Summary,
                status = item.Value.Status,
                viewCount = item.Value.ViewCount,
                readingTimeMinutes = item.Value.ReadingTimeMinutes,
                isFeatured = item.Value.IsFeatured,
                tagIds = item.Value.TagIds,
                tagNames = item.Value.TagNames,
                tagSlugs = item.Value.TagSlugs,
                tagNamesExact = item.Value.TagNames,
                seriesIds = item.Value.SeriesIds,
                seriesTitles = item.Value.SeriesTitles,
                savedBy = (item.Value.SavedBy ?? []).Select(saved => new
                {
                    userId = saved.UserId,
                    savedAt = new DateTime(saved.SavedAt, DateTimeKind.Utc)
                }),
                viewedBy = (item.Value.ViewedBy ?? []).Select(viewed => new
                {
                    userId = viewed.UserId,
                    viewedAt = new DateTime(viewed.ViewedAt, DateTimeKind.Utc),
                    readingProgress = viewed.ReadingProgress
                }),
                publishedAt = item.Value.PublishedAt is null ? (DateTime?)null : new DateTime(item.Value.PublishedAt.Value, DateTimeKind.Utc),
                createdAt = new DateTime(item.Value.CreatedAt, DateTimeKind.Utc),
                updatedAt = new DateTime(item.Value.UpdatedAt, DateTimeKind.Utc)
            })).ToArray();
        return elasticsearchClient.BulkAsync(operations);
    }

    private async IAsyncEnumerable<(EntityKey Key, PostSearch? Value)> EnrichAsync(PostCdcEvent[] events)
    {
        if (events.Length == 0)
            yield break;

        var deletedIds = events.Where(item => item.IsDeleted).Select(item => item.PostId).ToHashSet();

        foreach (var deletedId in deletedIds)
            yield return (new EntityKey { Id = deletedId }, null);

        var postIds = events.Where(item => item.PostId > 0 && !item.IsDeleted).Select(item => item.PostId).ToList();
        var categoryIds = events.Where(item => item.CategoryId.HasValue).Select(item => item.CategoryId!.Value).Distinct().ToArray();
        if (categoryIds.Length > 0)
            postIds.AddRange(await dbContext.Posts.AsNoTracking().Where(post =>
                post.CategoryId.HasValue && categoryIds.Contains(post.CategoryId.Value) ||
                post.Category != null && post.Category.ParentId.HasValue && categoryIds.Contains(post.Category.ParentId.Value))
                .Select(post => post.Id).ToArrayAsync());
        var tagIds = events.Where(item => item.TagId.HasValue).Select(item => item.TagId!.Value).Distinct().ToArray();
        if (tagIds.Length > 0)
            postIds.AddRange(await dbContext.Posts.AsNoTracking().Where(post => post.Tags.Any(tag => tagIds.Contains(tag.Id))).Select(post => post.Id).ToArrayAsync());
        var seriesIds = events.Where(item => item.SeriesId.HasValue).Select(item => item.SeriesId!.Value).Distinct().ToArray();
        if (seriesIds.Length > 0)
            postIds.AddRange(await dbContext.Posts.AsNoTracking().Where(post => post.Series.Any(series => seriesIds.Contains(series.Id))).Select(post => post.Id).ToArrayAsync());
        var ids = postIds.Where(id => !deletedIds.Contains(id)).Distinct().ToArray();
        if (ids.Length == 0) yield break;
        var posts = await dbContext.Posts.AsNoTracking().Where(post => ids.Contains(post.Id))
            .AsSplitQuery().Include(post => post.Category).ThenInclude(category => category!.Parent)
            .Include(post => post.Tags).Include(post => post.Series).ToListAsync();
        var saves = await dbContext.SavedPosts.AsNoTracking().Where(saved => ids.Contains(saved.PostId))
            .Select(saved => new { saved.PostId, saved.UserId, saved.SavedAt }).ToListAsync();
        var views = await dbContext.PostViews.AsNoTracking()
            .Where(view => ids.Contains(view.PostId) && view.ViewerId != null)
            .GroupBy(view => new { view.PostId, view.ViewerId })
            .Select(group => new
            {
                group.Key.PostId,
                UserId = group.Key.ViewerId!.Value,
                ViewedAt = group.Max(view => view.ViewedAt),
                ReadingProgress = group.Max(view => view.ReadingProgress)
            }).ToListAsync();
        var savesByPost = saves.ToLookup(saved => saved.PostId);
        var viewsByPost = views.ToLookup(view => view.PostId);
        foreach (var post in posts)
        {
            yield return (new EntityKey { Id = post.Id }, (PostSearch?)new PostSearch
            {
                Id = post.Id,
                AuthorId = post.AuthorId,
                CategoryId = post.CategoryId,
                CategoryName = post.Category?.Name,
                CategoryIds = post.Category == null ? [] : new[] { post.Category.Id, post.Category.Parent?.Id }
                .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList(),
                CategorySlugs = post.Category == null ? [] : new[] { post.Category.Slug, post.Category.Parent?.Slug }
                .Where(slug => slug != null).Select(slug => slug!).Distinct().ToList(),
                Title = post.Title,
                Slug = post.Slug,
                Summary = post.Summary,
                Status = post.Status,
                ViewCount = post.ViewCount,
                ReadingTimeMinutes = post.ReadingTimeMinutes,
                IsFeatured = post.IsFeatured,
                PublishedAt = post.PublishedAt?.Ticks,
                CreatedAt = post.CreatedAt.Ticks,
                UpdatedAt = post.UpdatedAt.Ticks,
                TagIds = post.Tags.Where(tag => tag.IsActive).Select(tag => tag.Id).Order().ToList(),
                AllTagIds = post.Tags.Select(tag => tag.Id).Order().ToList(),
                TagNames = post.Tags.Where(tag => tag.IsActive).OrderBy(tag => tag.Id).Select(tag => tag.Name).ToList(),
                TagSlugs = post.Tags.Where(tag => tag.IsActive).OrderBy(tag => tag.Id).Select(tag => tag.Slug).ToList(),
                SeriesIds = post.Series.Where(series => series.IsActive).Select(series => series.Id).Order().ToList(),
                AllSeriesIds = post.Series.Select(series => series.Id).Order().ToList(),
                SeriesTitles = post.Series.Where(series => series.IsActive).OrderBy(series => series.Id).Select(series => series.Title).ToList(),
                SavedBy = [.. savesByPost[post.Id].Select(saved => new PostSave
                {
                    UserId = saved.UserId,
                    SavedAt = saved.SavedAt.Ticks
                })],
                ViewedBy = [.. viewsByPost[post.Id].Select(view => new PostViewer
                {
                    UserId = view.UserId,
                    ViewedAt = view.ViewedAt.Ticks,
                    ReadingProgress = view.ReadingProgress
                })]
            });
        }
    }
}
