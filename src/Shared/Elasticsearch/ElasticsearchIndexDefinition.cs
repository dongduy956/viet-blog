namespace Elasticsearch;

public static class ElasticsearchIndexDefinition
{
    public static object Create(Dictionary<string, object?> properties, ElasticsearchIndexSettings? settings = null, object? analysis = null, bool dynamic = false)
    {
        settings ??= new ElasticsearchIndexSettings();
        return new
        {
            settings = new
            {
                index = new
                {
                    number_of_shards = settings.NumberOfShards,
                    number_of_replicas = settings.NumberOfReplicas,
                    refresh_interval = settings.RefreshInterval,
                    max_result_window = settings.MaxResultWindow,
                    max_ngram_diff = settings.MaxNgramDiff
                },
                analysis = analysis ?? ElasticsearchAnalysis.CreateDefault()
            },
            mappings = new { dynamic, _source = new { enabled = true }, properties }
        };
    }
}
