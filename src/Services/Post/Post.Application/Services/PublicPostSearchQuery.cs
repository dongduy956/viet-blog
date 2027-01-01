using Contracts.Common;
using Contracts.Protos.Post;
using Elasticsearch;
using ProtoBuf;

namespace Post.Application.Services;

public static class PublicPostSearchQuery
{
    public static Dictionary<string, object?> Build(
        PublicPostParams request,
        DateTime? asOf = null,
        long? savedByUserId = null,
        long? viewedByUserId = null) =>
        Build(request, asOf, null, false, savedByUserId, viewedByUserId);

    internal static Dictionary<string, object?> Build(
        PublicPostParams request,
        DateTime? asOf,
        PublicPostCursorPayload? cursor,
        bool reverse,
        long? savedByUserId,
        long? viewedByUserId)
    {
        var now = asOf ?? DateTime.UtcNow;
        var filters = PublishedFilters(now);
        var must = new List<object>();
        if (!string.IsNullOrWhiteSpace(request.Search))
            must.Add(ElasticsearchQuery.MultiMatch(request.Search.Trim(),
                ["title^3", "slug", "summary", "tagNames"], type: "bool_prefix",
                @operator: request.MatchAllWords ? "and" : null));
        if (request.CategoryId > 0)
            filters.Add(ElasticsearchQuery.Term("categoryId", request.CategoryId));
        if (!string.IsNullOrWhiteSpace(request.CategorySlug))
            filters.Add(ElasticsearchQuery.Term("categorySlugs", request.CategorySlug.Trim()));
        if (request.CategorySlugs.Count > 0)
            filters.Add(ElasticsearchQuery.Terms("categorySlugs", request.CategorySlugs));
        if (request.AuthorId > 0)
            filters.Add(ElasticsearchQuery.Term("authorId", request.AuthorId));
        if (request.TagId > 0)
            filters.Add(ElasticsearchQuery.Term("tagIds", request.TagId));
        if (!string.IsNullOrWhiteSpace(request.TagSlug))
            filters.Add(TagFilter([request.TagSlug.Trim()]));
        if (request.TagSlugs.Count > 0)
            filters.Add(TagFilter(request.TagSlugs));
        if (request.SeriesId > 0)
            filters.Add(ElasticsearchQuery.Term("seriesIds", request.SeriesId));
        if (request.HasIsFeatured)
            filters.Add(ElasticsearchQuery.Term("isFeatured", request.IsFeatured));
        if (request.MinReadingTime > 0 || request.MaxReadingTime > 0)
            filters.Add(ElasticsearchQuery.Range("readingTimeMinutes",
                gte: request.MinReadingTime > 0 ? request.MinReadingTime : null,
                lte: request.MaxReadingTime > 0 ? request.MaxReadingTime : null));

        var publishedSince = request.PublishedSince switch
        {
            "24h" => now.AddDays(-1),
            "7d" => now.AddDays(-7),
            "30d" => now.AddDays(-30),
            "1y" => new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            _ => (DateTime?)null
        };
        if (publishedSince != null)
            filters.Add(ElasticsearchQuery.Range("publishedAt", gte: publishedSince));
        if (request.ReadingTimeRanges.Count > 0)
        {
            var ranges = request.ReadingTimeRanges.Select(ReadingTimeFilter).ToArray();
            filters.Add(ElasticsearchQuery.Should(ranges));
        }
        if (savedByUserId is > 0)
            filters.Add(ElasticsearchQuery.Nested("savedBy",
                ElasticsearchQuery.Term("savedBy.userId", savedByUserId.Value), "none"));
        if (viewedByUserId is > 0)
            filters.Add(ElasticsearchQuery.Nested("viewedBy",
                ElasticsearchQuery.Term("viewedBy.userId", viewedByUserId.Value), "none"));
        var query = ElasticsearchQuery.Bool(must: must, filter: filters);
        if (cursor == null) return query;

        var sort = SortDefinitions(request, savedByUserId, viewedByUserId);
        return ElasticsearchQuery.Bool(
            must: [query],
            filter: [BuildCursorQuery(sort, CursorValues(cursor), reverse)]);
    }

    public static List<object> PublishedFilters(DateTime now) =>
    [
        ElasticsearchQuery.Term("status", "published"),
        ElasticsearchQuery.Range("publishedAt", lte: now)
    ];

    public static IReadOnlyList<object> Sort(
        PublicPostParams request,
        bool reverse,
        long? savedByUserId,
        long? viewedByUserId)
    {
        object SortField(SortDefinition definition)
        {
            var options = new Dictionary<string, object?>
            {
                ["order"] = definition.Descending != reverse ? "desc" : "asc"
            };
            if (definition.Mode != null) options["mode"] = definition.Mode;
            if (definition.NestedPath != null)
                options["nested"] = new { path = definition.NestedPath, filter = definition.NestedFilter };
            return new Dictionary<string, object?> { [definition.Field] = options };
        }

        return SortDefinitions(request, savedByUserId, viewedByUserId).Select(SortField).ToList();
    }

    internal static PublicPostCursorPayload DecodeCursor(
        PublicPostParams request,
        string cursor,
        long? savedByUserId,
        long? viewedByUserId)
    {
        try
        {
            if (cursor.Length > 4096) throw new FormatException();
            var expectedSort = CursorSort(request, savedByUserId, viewedByUserId);
            var payload = CursorHelper.Decode<PublicPostCursorPayload>(cursor);
            ValidateCursor(payload, expectedSort);
            return payload;
        }
        catch (Exception exception) when (exception is FormatException or IOException or OverflowException or
                                           ArgumentOutOfRangeException or ProtoBuf.ProtoException)
        {
            throw new ArgumentException("Invalid pagination cursor.", nameof(cursor), exception);
        }
    }

    private static IReadOnlyList<SortDefinition> SortDefinitions(
        PublicPostParams request,
        long? savedByUserId,
        long? viewedByUserId)
    {
        if (savedByUserId is > 0)
            return [new("savedBy.savedAt", NestedPath: "savedBy",
                NestedFilter: ElasticsearchQuery.Term("savedBy.userId", savedByUserId.Value), Mode: "max"), new("id")];
        if (viewedByUserId is > 0)
            return [new("viewedBy.viewedAt", NestedPath: "viewedBy",
                NestedFilter: ElasticsearchQuery.Term("viewedBy.userId", viewedByUserId.Value), Mode: "max"), new("id")];
        return request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "popular" => [new("viewCount"), new("publishedAt"), new("id")],
            "oldest" => [new("publishedAt", false), new("id", false)],
            "reading-time" => [new("readingTimeMinutes", false), new("publishedAt"), new("id")],
            "relevance" when !string.IsNullOrWhiteSpace(request.Search) =>
                [new("publishedAt"), new("id")],
            _ => [new("publishedAt"), new("id")]
        };
    }

    public static object ReadingTimeFilter(string range) => range switch
    {
        "<5" => ElasticsearchQuery.Range("readingTimeMinutes", lt: 5),
        "5-10" => ElasticsearchQuery.Range("readingTimeMinutes", gte: 5, lte: 10),
        ">10" => ElasticsearchQuery.Range("readingTimeMinutes", gt: 10),
        _ => ElasticsearchQuery.MatchNone()
    };

    private static object TagFilter(IEnumerable<string> tags) => ElasticsearchQuery.Should(
        ElasticsearchQuery.Terms("tagSlugs", tags), ElasticsearchQuery.Terms("tagNamesExact", tags));

    private static object BuildCursorQuery(
        IReadOnlyList<SortDefinition> sort,
        IReadOnlyList<object> cursor,
        bool reverse)
    {
        var branches = new List<object>();
        for (var index = 0; index < sort.Count; index++)
        {
            var filters = new List<object>();
            for (var previous = 0; previous < index; previous++)
                filters.Add(BuildFieldQuery(sort[previous],
                    ElasticsearchQuery.Term(sort[previous].Field, cursor[previous])));

            var descending = sort[index].Descending != reverse;
            filters.Add(BuildFieldQuery(sort[index], ElasticsearchQuery.Range(sort[index].Field,
                gt: descending ? null : cursor[index],
                lt: descending ? cursor[index] : null)));
            branches.Add(ElasticsearchQuery.Filter(filters.ToArray()));
        }
        return ElasticsearchQuery.Should(branches.ToArray());
    }

    private static object BuildFieldQuery(SortDefinition definition, object query)
    {
        if (definition.NestedPath == null) return query;
        var filters = new List<object>();
        if (definition.NestedFilter != null) filters.Add(definition.NestedFilter);
        filters.Add(query);
        return ElasticsearchQuery.Nested(definition.NestedPath,
            ElasticsearchQuery.Filter(filters.ToArray()), "none");
    }

    internal static PublicPostCursorSort CursorSort(
        PublicPostParams request,
        long? savedByUserId,
        long? viewedByUserId)
    {
        if (savedByUserId is > 0) return PublicPostCursorSort.Saved;
        if (viewedByUserId is > 0) return PublicPostCursorSort.Viewed;
        return request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "popular" => PublicPostCursorSort.Popular,
            "oldest" => PublicPostCursorSort.Oldest,
            "reading-time" => PublicPostCursorSort.ReadingTime,
            "relevance" when !string.IsNullOrWhiteSpace(request.Search) => PublicPostCursorSort.Relevance,
            _ => PublicPostCursorSort.Newest
        };
    }

    private static IReadOnlyList<object> CursorValues(PublicPostCursorPayload cursor) => cursor.Sort switch
    {
        PublicPostCursorSort.Newest or PublicPostCursorSort.Oldest or PublicPostCursorSort.Relevance =>
            [CursorDate(cursor.PublishedAtTicks), cursor.LastId],
        PublicPostCursorSort.Popular =>
            [cursor.ViewCount, CursorDate(cursor.PublishedAtTicks), cursor.LastId],
        PublicPostCursorSort.ReadingTime =>
            [cursor.ReadingTimeMinutes, CursorDate(cursor.PublishedAtTicks), cursor.LastId],
        PublicPostCursorSort.Saved or PublicPostCursorSort.Viewed =>
            [CursorDate(cursor.ActivityAtTicks), cursor.LastId],
        _ => throw new InvalidOperationException("Unsupported public post cursor sort.")
    };

    private static void ValidateCursor(PublicPostCursorPayload cursor, PublicPostCursorSort expectedSort)
    {
        if (cursor.Sort != expectedSort || cursor.LastId <= 0) throw new FormatException();
        switch (cursor.Sort)
        {
            case PublicPostCursorSort.Newest:
            case PublicPostCursorSort.Oldest:
            case PublicPostCursorSort.Relevance:
                _ = CursorDate(cursor.PublishedAtTicks);
                break;
            case PublicPostCursorSort.Popular:
                if (cursor.ViewCount < 0) throw new FormatException();
                _ = CursorDate(cursor.PublishedAtTicks);
                break;
            case PublicPostCursorSort.ReadingTime:
                if (cursor.ReadingTimeMinutes < 0) throw new FormatException();
                _ = CursorDate(cursor.PublishedAtTicks);
                break;
            case PublicPostCursorSort.Saved:
            case PublicPostCursorSort.Viewed:
                _ = CursorDate(cursor.ActivityAtTicks);
                break;
            default:
                throw new FormatException();
        }
    }

    private static DateTime CursorDate(long ticks)
    {
        if (ticks <= 0) throw new FormatException();
        return new DateTime(ticks, DateTimeKind.Utc);
    }

    private sealed record SortDefinition(
        string Field,
        bool Descending = true,
        string? NestedPath = null,
        object? NestedFilter = null,
        string? Mode = null);
}

internal enum PublicPostCursorSort
{
    Newest,
    Oldest,
    Popular,
    ReadingTime,
    Relevance,
    Saved,
    Viewed
}

[ProtoContract]
internal sealed class PublicPostCursorPayload
{
    [ProtoMember(1)]
    public PublicPostCursorSort Sort { get; set; }

    [ProtoMember(2)]
    public long LastId { get; set; }

    [ProtoMember(3)]
    public long PublishedAtTicks { get; set; }

    [ProtoMember(4)]
    public long ActivityAtTicks { get; set; }

    [ProtoMember(5)]
    public long ViewCount { get; set; }

    [ProtoMember(6)]
    public int ReadingTimeMinutes { get; set; }

}
