namespace Elasticsearch;

public static class ElasticsearchFields
{
    public static Dictionary<string, object?> Long() => Type("long");
    public static Dictionary<string, object?> Integer() => Type("integer");
    public static Dictionary<string, object?> Double() => Type("double");
    public static Dictionary<string, object?> Boolean() => Type("boolean");
    public static Dictionary<string, object?> Date
    (string format = "strict_date_optional_time||epoch_millis")
    =>
    new()
    {
        ["type"] = "date",
        ["format"] = format
    };

    public static Dictionary<string, object?> Keyword(string? normalizer = ElasticsearchAnalysis.KeywordLowercaseNormalizer, int? ignoreAbove = 255)
    {
        var field = Type("keyword");
        if (normalizer is not null) field["normalizer"] = normalizer;
        if (ignoreAbove.HasValue) field["ignore_above"] = ignoreAbove.Value;
        return field;
    }

    public static Dictionary<string, object?> Text(string analyzer = ElasticsearchAnalysis.StandardFoldingAnalyzer, string? searchAnalyzer = ElasticsearchAnalysis.StandardFoldingAnalyzer, Dictionary<string, object?>? fields = null)
    {
        var field = new Dictionary<string, object?> { ["type"] = "text", ["analyzer"] = analyzer };
        if (searchAnalyzer is not null) field["search_analyzer"] = searchAnalyzer;
        if (fields is not null) field["fields"] = fields;
        return field;
    }

    public static Dictionary<string, object?> Nested(Dictionary<string, object?> properties) => new()
    {
        ["type"] = "nested",
        ["properties"] = properties
    };
    public static Dictionary<string, object?> Object(Dictionary<string, object?> properties) => new()
    {
        ["type"] = "object",
        ["properties"] = properties
    };
    private static Dictionary<string, object?> Type(string type) => new() { ["type"] = type };
}
