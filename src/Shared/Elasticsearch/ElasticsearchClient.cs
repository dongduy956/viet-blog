using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Elasticsearch;

public sealed class ElasticsearchClient(HttpClient httpClient) : IElasticsearchClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    public async Task EnsureCreatedAsync(
        string indexName,
        object definition,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indexName);
        ArgumentNullException.ThrowIfNull(definition);
        using var response = await httpClient.PutAsync(
            $"/{indexName}",
            JsonContent(definition),
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task EnsureDeletedAsync(
        string indexName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indexName);
        using var getResponse = await httpClient.GetAsync($"/{indexName}", cancellationToken);
        if (getResponse.StatusCode == HttpStatusCode.NotFound)
            return;

        getResponse.EnsureSuccessStatusCode();
        using var response = await httpClient.DeleteAsync($"/{indexName}", cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task SetRefreshIntervalAsync(
        string indexName,
        string refreshInterval,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indexName);
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshInterval);
        var setting = new { index = new { refresh_interval = refreshInterval } };
        using var response = await httpClient.PutAsync(
            $"/{indexName}/_settings",
            JsonContent(setting),
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task RefreshAsync(
        string indexName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indexName);
        using var response = await httpClient.PostAsync(
            $"/{indexName}/_refresh",
            content: null,
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<int> BulkAsync(
        IEnumerable<ElasticsearchBulkOperation> operations,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operations);
        var items = operations.ToArray();
        if (items.Length == 0)
            return 0;

        var payload = new StringBuilder();
        foreach (var operation in items)
        {
            var metadata = new Dictionary<string, object?>
            {
                ["_index"] = operation.Index,
                ["_id"] = operation.Id
            };
            if (operation.Routing is not null)
                metadata["routing"] = operation.Routing;

            payload.AppendLine(JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                [operation.Action] = metadata
            }, JsonOptions));
            if (operation.Document is not null)
                payload.AppendLine(JsonSerializer.Serialize(operation.Document, operation.Document.GetType(), JsonOptions));
        }

        using var response = await httpClient.PostAsync(
            "/_bulk",
            new StringContent(payload.ToString(), Encoding.UTF8, "application/x-ndjson"),
            cancellationToken);
        response.EnsureSuccessStatusCode();
        return items.Length;
    }

    public async Task<ElasticsearchSearchResult> SearchAsync(
        string indexName,
        object body,
        object? routing = null,
        CancellationToken cancellationToken = default)
    {
        ValidateSearch(indexName, body);
        using var response = await httpClient.PostAsync(
            SearchPath(indexName, routing), JsonContent(body), cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await ReadDocumentAsync(response, cancellationToken);
        var page = ReadSearchPage(document.RootElement);
        return page;
    }

    public async Task<ElasticsearchSearchResult> ScrollAsync(
        string indexName,
        object? body = null,
        string? scrollId = null,
        string scroll = "1m",
        object? routing = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indexName);
        ArgumentException.ThrowIfNullOrWhiteSpace(scroll);
        string path;
        object requestBody;
        if (string.IsNullOrWhiteSpace(scrollId))
        {
            ArgumentNullException.ThrowIfNull(body);
            path = AddQueryString(SearchPath(indexName, routing), "scroll", scroll);
            requestBody = body;
        }
        else
        {
            path = "/_search/scroll";
            requestBody = new { scroll, scroll_id = scrollId };
        }
        using var response = await httpClient.PostAsync(path, JsonContent(requestBody), cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await ReadDocumentAsync(response, cancellationToken);
        var page = ReadSearchPage(document.RootElement);
        return page;
    }

    public async Task ClearScrollAsync(
        string scrollId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scrollId);
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/_search/scroll")
        {
            Content = JsonContent(new
            {
                scroll_id = new[] { scrollId }
            })
        };
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static void ValidateSearch(string indexName, object body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indexName);
        ArgumentNullException.ThrowIfNull(body);
    }

    private static string SearchPath(string indexName, object? routing)
    {
        var path = $"/{Uri.EscapeDataString(indexName)}/_search";
        if (routing is null)
            return path;
        var value = Convert.ToString(routing, System.Globalization.CultureInfo.InvariantCulture)!;
        return AddQueryString(path, "routing", value);
    }

    private static string AddQueryString(string path, string name, string value) =>
        $"{path}{(path.Contains('?') ? '&' : '?')}{name}={Uri.EscapeDataString(value)}";

    private static async Task<JsonDocument> ReadDocumentAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken) =>
        await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);

    private static ElasticsearchSearchResult ReadSearchPage(JsonElement root)
    {
        var hits = root.GetProperty("hits");
        var totalElement = hits.GetProperty("total");
        var total = totalElement.ValueKind == JsonValueKind.Object
            ? totalElement.GetProperty("value").GetInt64()
            : totalElement.GetInt64();
        var searchHits = hits.GetProperty("hits")
            .EnumerateArray()
            .Select(hit => new ElasticsearchSearchHit(
                JsonSerializer.Deserialize<long>(hit.GetProperty("_id").GetRawText(), JsonOptions),
                hit.TryGetProperty("sort", out var sort)
                    ? sort.EnumerateArray().Select(value => value.Clone()).ToArray()
                    : []))
            .ToArray();
        var scrollId = root.TryGetProperty("_scroll_id", out var value)
            ? value.GetString()
            : null;
        return new ElasticsearchSearchResult(total, searchHits.Select(hit => hit.Id).ToArray(), scrollId,
            searchHits, root.TryGetProperty("aggregations", out var aggregations) ? aggregations.Clone() : null);
    }

    private static StringContent JsonContent(object value) =>
        new(JsonSerializer.Serialize(value, value.GetType(), JsonOptions), Encoding.UTF8, "application/json");
}
