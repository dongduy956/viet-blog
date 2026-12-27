using System.Text.Json;

namespace Elasticsearch;

public sealed record ElasticsearchSearchResult(
    long Total,
    IReadOnlyList<long> Ids,
    string? ScrollId = null,
    IReadOnlyList<ElasticsearchSearchHit>? Hits = null,
    JsonElement? Aggregations = null);

public sealed record ElasticsearchSearchHit(long Id, IReadOnlyList<JsonElement> Sort);
