namespace Elasticsearch;

public sealed record ElasticsearchBulkOperation
{
    private ElasticsearchBulkOperation(
        string action,
        string index,
        object id,
        object? document,
        object? routing)
    {
        Action = action;
        Index = index;
        Id = id;
        Document = document;
        Routing = routing;
    }

    public string Action { get; }

    public string Index { get; }

    public object Id { get; }

    public object? Document { get; }

    public object? Routing { get; }

    public static ElasticsearchBulkOperation IndexDocument(
        string index,
        object id,
        object document,
        object? routing = null) => new("index", index, id, document, routing);

    public static ElasticsearchBulkOperation Delete(
        string index,
        object id,
        object? routing = null) => new("delete", index, id, null, routing);
}
