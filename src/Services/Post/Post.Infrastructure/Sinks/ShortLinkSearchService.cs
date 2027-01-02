using Contracts.Common;
using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Post.Infrastructure.Sinks;

public sealed class ShortLinkSearchService(
    PostDbContext dbContext,
    IElasticsearchClient elasticsearchClient,
    IConfiguration configuration,
    IServiceScopeFactory scopeFactory)
    : ElasticsearchSearchServiceBase(
        elasticsearchClient,
        configuration["ShortLinkSearch:Index"] ?? "short-links",
        IndexDefinition),
        IShortLinkSearchService
{
    private static readonly object IndexDefinition = ElasticsearchIndexDefinition.Create(
        new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["codeSearch"] = WildcardField(),
            ["targetType"] = ElasticsearchFields.Keyword(),
            ["targetId"] = ElasticsearchFields.Long(),
            ["targetUrlSearch"] = WildcardField(),
            ["targetLabel"] = PrefixField(),
            ["targetLabelSearch"] = WildcardField(),
            ["targetSlugSearch"] = WildcardField(),
            ["isShared"] = ElasticsearchFields.Boolean(),
            ["note"] = PrefixField(),
            ["noteSearch"] = WildcardField(),
            ["utmSource"] = ElasticsearchFields.Keyword(),
            ["utmMedium"] = ElasticsearchFields.Keyword(),
            ["utmCampaign"] = PrefixField(),
            ["utmCampaignSearch"] = WildcardField(),
            ["hasPassword"] = ElasticsearchFields.Boolean(),
            ["expiresAt"] = ElasticsearchFields.Date(),
            ["isActive"] = ElasticsearchFields.Boolean(),
            ["clickCount"] = ElasticsearchFields.Long(),
            ["createdBy"] = ElasticsearchFields.Long(),
            ["createdAt"] = ElasticsearchFields.Date(),
            ["updatedAt"] = ElasticsearchFields.Date()
        });

    public async Task<IEnumerable<(EntityKey Key, ShortLinkSearch? Value)>> GetAggregateDataAsync(
        long? sinceId,
        int size)
    {
        var events = await dbContext.ShortLinks
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(link => sinceId == null || link.Id < sinceId)
            .OrderByDescending(link => link.Id)
            .Take(size)
            .Select(link => new ShortLinkCdcEvent { LinkId = link.Id, ActionType = ShortLinkActionType.Init })
            .ToArrayAsync();

        return await GetAggregateDataAsync(events);
    }

    public async Task<IEnumerable<(EntityKey Key, ShortLinkSearch? Value)>> GetAggregateDataAsync(
        params ShortLinkCdcEvent[] events)
    {
        var actions = new Dictionary<long, ShortLinkActionType>();
        foreach (var linkId in await FindLinksToAsync(events))
            actions[linkId] = ShortLinkActionType.Update;
        foreach (var item in events)
            if (item.LinkId is { } linkId) actions[linkId] = item.ActionType;
        if (actions.Count == 0) return [];

        var ids = actions.Keys.ToArray();
        var links = await dbContext.ShortLinks.AsNoTracking().Where(link => ids.Contains(link.Id)).ToListAsync();
        // A deleted post still names its links.
        var postIds = links.Where(link => link.TargetType == "post").Select(link => link.TargetId).ToArray();
        var posts = await dbContext.Posts.IgnoreQueryFilters().AsNoTracking()
            .Where(post => postIds.Contains(post.Id))
            .Select(post => new { post.Id, post.Title, post.Slug })
            .ToDictionaryAsync(post => post.Id);
        var authorIds = links.Where(link => link.TargetType == "author")
            .Select(link => link.TargetId).OfType<long>().Distinct().ToArray();
        var authors = authorIds.Length == 0 ? null : await GetAuthorNamesAsync(authorIds);

        var documents = links.Select(link =>
        {
            var targetId = link.TargetId ?? 0;
            var post = link.TargetType == "post" ? posts.GetValueOrDefault(targetId) : null;
            var author = link.TargetType == "author" ? authors?.GetValueOrDefault(targetId) : null;
            return new ShortLinkSearch
            {
                Id = link.Id,
                Code = link.Code,
                TargetType = link.TargetType,
                TargetId = link.TargetId,
                TargetUrl = link.TargetUrl,
                TargetLabel = post?.Title ?? author,
                TargetSlug = post?.Slug,
                IsShared = link.IsShared,
                Note = link.Note,
                UtmSource = link.UtmSource,
                UtmMedium = link.UtmMedium,
                UtmCampaign = link.UtmCampaign,
                HasPassword = link.PasswordHash != null,
                ExpiresAt = link.ExpiresAt?.Ticks,
                IsActive = link.IsActive,
                ClickCount = link.ClickCount,
                CreatedBy = link.CreatedBy,
                CreatedAt = link.CreatedAt.Ticks,
                UpdatedAt = link.UpdatedAt.Ticks,
                ActionType = actions[link.Id]
            };
        }).ToDictionary(document => document.Id);

        // Links that are gone from the table leave the index as well.
        return ids.Select(id => (new EntityKey { Id = id }, documents.GetValueOrDefault(id))).ToArray();
    }

    public Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, ShortLinkSearch? Value)> data)
    {
        var operations = data
            .Select(item => item.Value is null
                ? ElasticsearchBulkOperation.Delete(IndexName, item.Key.Id)
                : ElasticsearchBulkOperation.IndexDocument(IndexName, item.Value.Id, new
                {
                    id = item.Value.Id,
                    codeSearch = item.Value.Code,
                    targetType = item.Value.TargetType,
                    targetId = item.Value.TargetId,
                    targetUrlSearch = item.Value.TargetUrl,
                    targetLabel = item.Value.TargetLabel,
                    targetLabelSearch = item.Value.TargetLabel,
                    targetSlugSearch = item.Value.TargetSlug,
                    isShared = item.Value.IsShared,
                    note = item.Value.Note,
                    noteSearch = item.Value.Note,
                    utmSource = item.Value.UtmSource,
                    utmMedium = item.Value.UtmMedium,
                    utmCampaign = item.Value.UtmCampaign,
                    utmCampaignSearch = item.Value.UtmCampaign,
                    hasPassword = item.Value.HasPassword,
                    expiresAt = item.Value.ExpiresAt is { } expiresAt ? Utc(expiresAt) : (DateTime?)null,
                    isActive = item.Value.IsActive,
                    clickCount = item.Value.ClickCount,
                    createdBy = item.Value.CreatedBy,
                    createdAt = Utc(item.Value.CreatedAt),
                    updatedAt = Utc(item.Value.UpdatedAt)
                }))
            .ToArray();

        return ElasticsearchClient.BulkAsync(operations);
    }

    private async Task<List<long>> FindLinksToAsync(ShortLinkCdcEvent[] events)
    {
        var postIds = events.Where(item => item.PostId != null).Select(item => item.PostId).Distinct().ToArray();
        var authorIds = events.Where(item => item.AuthorId != null).Select(item => item.AuthorId).Distinct().ToArray();
        if (postIds.Length == 0 && authorIds.Length == 0) return [];

        return await dbContext.ShortLinks
            .Where(link => link.TargetType == "post" && postIds.Contains(link.TargetId) ||
                           link.TargetType == "author" && authorIds.Contains(link.TargetId))
            .Select(link => link.Id)
            .ToListAsync();
    }

    /// <summary>Auth keeps the names. The resolver remembers them, so a worker that kept one would miss a new name.</summary>
    private async Task<IReadOnlyDictionary<long, string>> GetAuthorNamesAsync(IEnumerable<long> authorIds)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var names = await scope.ServiceProvider.GetRequiredService<IExportRelationResolver>().GetUserNamesAsync(authorIds);
        return names.Where(name => name.Value.Length > 0).ToDictionary();
    }

    private static Dictionary<string, object?> PrefixField() => ElasticsearchFields.Text(
        ElasticsearchAnalysis.PrefixLongAnalyzer,
        ElasticsearchAnalysis.SearchFoldingAnalyzer);

    /// <summary>Finds a piece of a word, such as the middle of an address.</summary>
    private static Dictionary<string, object?> WildcardField() => new() { ["type"] = "wildcard" };

    private static DateTime Utc(long ticks) => new(ticks, DateTimeKind.Utc);
}
