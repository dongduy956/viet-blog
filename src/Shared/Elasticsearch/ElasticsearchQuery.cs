namespace Elasticsearch;

public static class ElasticsearchQuery
{
    public static Dictionary<string, object?> MatchAll() => Wrap("match_all", new { });
    public static Dictionary<string, object?> MatchNone() => Wrap("match_none", new { });

    public static Dictionary<string, object?> Match(string field, object value, string? @operator = null, int? fuzziness = null) =>
        FieldQuery("match", field, value, query =>
        {
            Add(query, "operator", @operator); Add(query, "fuzziness", fuzziness);
        });

    public static Dictionary<string, object?> MatchPhrase(string field, object value, int? slop = null) =>
        FieldQuery("match_phrase", field, value, query => Add(query, "slop", slop));

    public static Dictionary<string, object?> MatchPhrasePrefix(string field, object value, int? maxExpansions = null) =>
        FieldQuery("match_phrase_prefix", field, value, query => Add(query, "max_expansions", maxExpansions));

    public static Dictionary<string, object?> MultiMatch(object value, IEnumerable<string> fields, string? type = null, string? @operator = null, int? fuzziness = null, string? minimumShouldMatch = null)
    {
        var query = new Dictionary<string, object?>
        {
            ["query"] = value,
            ["fields"] = fields.ToArray()
        };
        Add(query, "type", type);
        Add(query, "operator", @operator);
        Add(query, "fuzziness", fuzziness);
        Add(query, "minimum_should_match", minimumShouldMatch);
        return Wrap("multi_match", query);
    }

    public static Dictionary<string, object?> Term(string field, object value, double? boost = null) =>
        ValueFieldQuery("term", field, value, query => Add(query, "boost", boost));

    public static Dictionary<string, object?> Terms<T>(string field, IEnumerable<T> values) =>
        Wrap("terms", new Dictionary<string, object?> { [field] = values.ToArray() });

    public static Dictionary<string, object?> Range(string field, object? gt = null, object? gte = null, object? lt = null, object? lte = null, string? format = null, string? timeZone = null)
    {
        var range = new Dictionary<string, object?>();
        Add(range, "gt", gt);
        Add(range, "gte", gte);
        Add(range, "lt", lt);
        Add(range, "lte", lte);
        Add(range, "format", format);
        Add(range, "time_zone", timeZone);
        return Wrap("range", new Dictionary<string, object?> { [field] = range });
    }

    public static Dictionary<string, object?> Exists(string field) => Wrap("exists", new { field });
    public static Dictionary<string, object?> Prefix(string field, string value, bool? caseInsensitive = null) => ValueFieldQuery("prefix", field, value, query => Add(query, "case_insensitive", caseInsensitive));
    public static Dictionary<string, object?> Wildcard(string field, string value, bool? caseInsensitive = null) => ValueFieldQuery("wildcard", field, value, query => Add(query, "case_insensitive", caseInsensitive));
    public static Dictionary<string, object?> Regexp(string field, string value, bool? caseInsensitive = null) => ValueFieldQuery("regexp", field, value, query => Add(query, "case_insensitive", caseInsensitive));
    public static Dictionary<string, object?> Fuzzy(string field, object value, int? fuzziness = null) => ValueFieldQuery("fuzzy", field, value, query => Add(query, "fuzziness", fuzziness));
    public static Dictionary<string, object?> Ids<T>(IEnumerable<T> ids) => Wrap("ids", new { values = ids.ToArray() });

    public static Dictionary<string, object?> Bool(IEnumerable<object>? must = null, IEnumerable<object>? filter = null, IEnumerable<object>? should = null, IEnumerable<object>? mustNot = null, int? minimumShouldMatch = null)
    {
        var value = new Dictionary<string, object?>();
        AddQueries(value, "must", must);
        AddQueries(value, "filter", filter);
        AddQueries(value, "should", should);
        AddQueries(value, "must_not", mustNot);
        Add(value, "minimum_should_match", minimumShouldMatch);
        return Wrap("bool", value);
    }

    public static Dictionary<string, object?> Must(params object[] queries) => Bool(must: queries);
    public static Dictionary<string, object?> Filter(params object[] queries) => Bool(filter: queries);
    public static Dictionary<string, object?> Should(params object[] queries) => Bool(should: queries, minimumShouldMatch: 1);
    public static Dictionary<string, object?> MustNot(params object[] queries) => Bool(mustNot: queries);

    public static Dictionary<string, object?> Nested(string path, object query, string? scoreMode = null)
    {
        var nested = new Dictionary<string, object?> { ["path"] = path, ["query"] = query };
        Add(nested, "score_mode", scoreMode); return Wrap("nested", nested);
    }

    public static Dictionary<string, object?> QueryString(string query, IEnumerable<string>? fields = null, string? defaultOperator = null) => QueryStringQuery("query_string", query, fields, defaultOperator);
    public static Dictionary<string, object?> SimpleQueryString(string query, IEnumerable<string>? fields = null, string? defaultOperator = null) => QueryStringQuery("simple_query_string", query, fields, defaultOperator);

    public static Dictionary<string, object?> ConstantScore(object filter, double? boost = null)
    {
        var value = new Dictionary<string, object?> { ["filter"] = filter }; Add(value, "boost", boost); return Wrap("constant_score", value);
    }

    public static Dictionary<string, object?> DisMax(IEnumerable<object> queries, double? tieBreaker = null)
    {
        var value = new Dictionary<string, object?> { ["queries"] = queries.ToArray() }; Add(value, "tie_breaker", tieBreaker); return Wrap("dis_max", value);
    }

    private static Dictionary<string, object?> QueryStringQuery(string type, string query, IEnumerable<string>? fields, string? defaultOperator)
    {
        var value = new Dictionary<string, object?> { ["query"] = query }; if (fields is not null) value["fields"] = fields.ToArray(); Add(value, "default_operator", defaultOperator); return Wrap(type, value);
    }

    private static Dictionary<string, object?> FieldQuery(string type, string field, object value, Action<Dictionary<string, object?>> configure)
    {
        var options = new Dictionary<string, object?> { ["query"] = value }; configure(options); return Wrap(type, new Dictionary<string, object?> { [field] = options });
    }

    private static Dictionary<string, object?> ValueFieldQuery(string type, string field, object value, Action<Dictionary<string, object?>> configure)
    {
        var options = new Dictionary<string, object?> { ["value"] = value };
        configure(options);
        return Wrap(type, new Dictionary<string, object?> { [field] = options });
    }

    private static Dictionary<string, object?> Wrap(string name, object value) => new() { [name] = value };
    private static void AddQueries(Dictionary<string, object?> target, string name, IEnumerable<object>? values) { if (values is not null) target[name] = values.ToArray(); }
    private static void Add<T>(Dictionary<string, object?> target, string name, T? value) { if (value is not null) target[name] = value; }
}
