namespace Elasticsearch;

public sealed record ElasticsearchIndexSettings
{
    public int NumberOfShards { get; init; } = 1;

    public int NumberOfReplicas { get; init; }

    public string RefreshInterval { get; init; } = "3s";

    public int MaxResultWindow { get; init; } = 10_000_000;

    public int MaxNgramDiff { get; init; } = 253;
}
