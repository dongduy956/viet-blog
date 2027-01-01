using System.Net;
using System.Text;
using System.Text.Json;
using Elasticsearch;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

public class ElasticsearchTests
{
    [Fact]
    public void Default_definition_contains_common_settings_analysis_and_mapping()
    {
        var definition = ElasticsearchIndexDefinition.Create(new Dictionary<string, object?>
        {
            ["id"] = ElasticsearchFields.Long(),
            ["name"] = ElasticsearchFields.Text(
                ElasticsearchAnalysis.PrefixLongAnalyzer,
                ElasticsearchAnalysis.SearchFoldingAnalyzer,
                new Dictionary<string, object?> { ["keyword"] = ElasticsearchFields.Keyword() }),
            ["createdAt"] = ElasticsearchFields.Date()
        });

        var root = JsonSerializer.SerializeToElement(definition);
        var settings = root.GetProperty("settings");
        Assert.Equal(1, settings.GetProperty("index").GetProperty("number_of_shards").GetInt32());
        Assert.Equal(253, settings.GetProperty("index").GetProperty("max_ngram_diff").GetInt32());
        Assert.Equal("edge_ngram", settings.GetProperty("analysis").GetProperty("filter").GetProperty("edge_ngram_2_255").GetProperty("type").GetString());
        Assert.Equal("uax_url_email", settings.GetProperty("analysis").GetProperty("analyzer").GetProperty(ElasticsearchAnalysis.EmailPrefixAnalyzer).GetProperty("tokenizer").GetString());
        Assert.Equal("ngram", settings.GetProperty("analysis").GetProperty("filter").GetProperty(ElasticsearchAnalysis.NgramAnalyzer).GetProperty("type").GetString());
        Assert.Equal("standard", settings.GetProperty("analysis").GetProperty("analyzer").GetProperty(ElasticsearchAnalysis.NgramAnalyzer).GetProperty("tokenizer").GetString());
        Assert.Equal(
            ["lowercase", "ascii_folding", "reverse", "edge_ngram_2_20", "reverse"],
            settings.GetProperty("analysis").GetProperty("analyzer").GetProperty(ElasticsearchAnalysis.SuffixShortAnalyzer).GetProperty("filter")
                .EnumerateArray()
                .Select(value => value.GetString()!)
                .ToArray());
        Assert.False(root.GetProperty("mappings").GetProperty("dynamic").GetBoolean());
        Assert.Equal(
            ElasticsearchAnalysis.PrefixLongAnalyzer,
            root.GetProperty("mappings").GetProperty("properties").GetProperty("name").GetProperty("analyzer").GetString());
    }

    [Fact]
    public void Field_helpers_cover_common_elasticsearch_types()
    {
        Assert.Equal("long", ElasticsearchFields.Long()["type"]);
        Assert.Equal("integer", ElasticsearchFields.Integer()["type"]);
        Assert.Equal("double", ElasticsearchFields.Double()["type"]);
        Assert.Equal("boolean", ElasticsearchFields.Boolean()["type"]);
        Assert.Equal("date", ElasticsearchFields.Date()["type"]);
        Assert.Equal("keyword", ElasticsearchFields.Keyword()["type"]);
        Assert.Equal("text", ElasticsearchFields.Text()["type"]);
        Assert.Equal("nested", ElasticsearchFields.Nested([])["type"]);
        Assert.Equal("object", ElasticsearchFields.Object([])["type"]);
    }

    [Fact]
    public async Task Client_writes_index_lifecycle_and_bulk_requests()
    {
        var handler = new RecordingHandler();
        var client = CreateClient(handler);
        var definition = ElasticsearchIndexDefinition.Create(
            new Dictionary<string, object?> { ["id"] = ElasticsearchFields.Long() });

        await client.EnsureCreatedAsync("roles", definition);
        await client.SetRefreshIntervalAsync("roles", "-1");
        await client.RefreshAsync("roles");
        var count = await client.BulkAsync(
        [
            ElasticsearchBulkOperation.IndexDocument("roles", 1, new { id = 1, name = "Admin" }),
            ElasticsearchBulkOperation.Delete("roles", 2, routing: 10)
        ]);

        Assert.Equal(2, count);
        Assert.Collection(
            handler.Requests,
            request => AssertRequest(request, HttpMethod.Put, "/roles"),
            request => AssertRequest(request, HttpMethod.Put, "/roles/_settings"),
            request => AssertRequest(request, HttpMethod.Post, "/roles/_refresh"),
            request =>
            {
                AssertRequest(request, HttpMethod.Post, "/_bulk");
                Assert.Equal("application/x-ndjson", request.ContentType);
                Assert.Contains("\"index\":{\"_index\":\"roles\",\"_id\":1}", request.Body);
                Assert.Contains("\"delete\":{\"_index\":\"roles\",\"_id\":2,\"routing\":10}", request.Body);
                Assert.EndsWith(Environment.NewLine, request.Body);
            });
    }

    [Fact]
    public async Task Ensure_deleted_skips_delete_when_index_does_not_exist()
    {
        var handler = new RecordingHandler(statuses: [HttpStatusCode.NotFound]);
        var client = CreateClient(handler);

        await client.EnsureDeletedAsync("missing-index");

        var request = Assert.Single(handler.Requests);
        AssertRequest(request, HttpMethod.Get, "/missing-index");
    }

    [Fact]
    public void Registration_adds_typed_elasticsearch_client()
    {
        var services = new ServiceCollection();

        services.AddElasticsearch("http://localhost:9200");

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IElasticsearchClient));
    }

    [Fact]
    public void Query_helpers_build_common_bool_full_text_and_term_queries()
    {
        var query = ElasticsearchQuery.Bool(
            must: [ElasticsearchQuery.Match("name", "admin", @operator: "and")],
            filter:
            [
                ElasticsearchQuery.Term("isActive", true),
                ElasticsearchQuery.Range("createdAt", gte: "now-30d")
            ],
            should: [ElasticsearchQuery.Prefix("code.keyword", "ADM")],
            mustNot: [ElasticsearchQuery.Exists("deletedAt")],
            minimumShouldMatch: 1);

        var boolean = JsonSerializer.SerializeToElement(query).GetProperty("bool");
        Assert.Equal("admin", boolean.GetProperty("must")[0].GetProperty("match").GetProperty("name").GetProperty("query").GetString());
        Assert.True(boolean.GetProperty("filter")[0].GetProperty("term").GetProperty("isActive").GetProperty("value").GetBoolean());
        Assert.Equal("now-30d", boolean.GetProperty("filter")[1].GetProperty("range").GetProperty("createdAt").GetProperty("gte").GetString());
        Assert.Equal("ADM", boolean.GetProperty("should")[0].GetProperty("prefix").GetProperty("code.keyword").GetProperty("value").GetString());
        Assert.Equal("deletedAt", boolean.GetProperty("must_not")[0].GetProperty("exists").GetProperty("field").GetString());
        Assert.Equal(1, boolean.GetProperty("minimum_should_match").GetInt32());
    }

    [Fact]
    public async Task Search_sends_body_and_routing_then_returns_total_and_typed_ids()
    {
        var handler = new RecordingHandler(responses:
        [
            """{"hits":{"total":{"value":2,"relation":"eq"},"hits":[{"_id":"10"},{"_id":"11"}]}}"""
        ]);
        var client = CreateClient(handler);
        var body = new { query = ElasticsearchQuery.MatchAll() };

        var result = await client.SearchAsync("roles", body, routing: "tenant 1");

        Assert.Equal(2, result.Total);
        Assert.Equal([10L, 11L], result.Ids);
        var request = Assert.Single(handler.Requests);
        AssertRequest(request, HttpMethod.Post, "/roles/_search");
        Assert.Equal("?routing=tenant%201", request.Query);
        Assert.Equal(JsonSerializer.Serialize(body), request.Body);
    }

    [Fact]
    public async Task Search_preserves_sort_values_and_aggregations_after_response_disposal()
    {
        var handler = new RecordingHandler(responses:
        [
            """{"hits":{"total":{"value":1},"hits":[{"_id":"10","sort":[1000,10]}]},"aggregations":{"views":{"value":7}}}"""
        ]);
        var client = CreateClient(handler);

        var result = await client.SearchAsync("posts", new { size = 1 });

        var hit = Assert.Single(result.Hits!);
        Assert.Equal(1000, hit.Sort[0].GetInt64());
        Assert.Equal(10, hit.Sort[1].GetInt64());
        Assert.Equal(7, result.Aggregations!.Value.GetProperty("views").GetProperty("value").GetInt64());
    }

    [Fact]
    public async Task Scroll_returns_one_page_and_caller_can_continue_and_clear()
    {
        var handler = new RecordingHandler(responses:
        [
            """{"_scroll_id":"scroll-1","hits":{"total":{"value":3,"relation":"eq"},"hits":[{"_id":"1"},{"_id":"2"}]}}""",
            """{"_scroll_id":"scroll-2","hits":{"total":{"value":3,"relation":"eq"},"hits":[{"_id":"3"}]}}""",
            "{}"
        ]);
        var client = CreateClient(handler);

        var firstPage = await client.ScrollAsync(
            "roles",
            new { size = 2, query = ElasticsearchQuery.MatchAll() },
            scroll: "2m",
            routing: 99);
        var secondPage = await client.ScrollAsync(
            "roles",
            scrollId: firstPage.ScrollId,
            scroll: "2m");
        await client.ClearScrollAsync(secondPage.ScrollId!);

        Assert.Equal(3, firstPage.Total);
        Assert.Equal([1L, 2L], firstPage.Ids);
        Assert.Equal("scroll-1", firstPage.ScrollId);
        Assert.Equal([3L], secondPage.Ids);
        Assert.Equal("scroll-2", secondPage.ScrollId);
        Assert.Collection(
            handler.Requests,
            request =>
            {
                AssertRequest(request, HttpMethod.Post, "/roles/_search");
                Assert.Equal("?routing=99&scroll=2m", request.Query);
            },
            request => AssertRequest(request, HttpMethod.Post, "/_search/scroll"),
            request =>
            {
                AssertRequest(request, HttpMethod.Delete, "/_search/scroll");
                Assert.Contains("scroll-2", request.Body);
            });
    }

    private static ElasticsearchClient CreateClient(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:9200") });

    private static void AssertRequest(
        RecordedRequest request,
        HttpMethod method,
        string path)
    {
        Assert.Equal(method, request.Method);
        Assert.Equal(path, request.Path);
    }

    private sealed class RecordingHandler(
        HttpStatusCode[]? statuses = null,
        string[]? responses = null) : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> statuses = new(statuses ?? []);
        private readonly Queue<string> responses = new(responses ?? []);

        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(new RecordedRequest(
                request.Method,
                request.RequestUri!.AbsolutePath,
                request.RequestUri.Query,
                request.Content is null
                    ? string.Empty
                    : await request.Content.ReadAsStringAsync(cancellationToken),
                request.Content?.Headers.ContentType?.MediaType));
            return new HttpResponseMessage(
                statuses.TryDequeue(out var status) ? status : HttpStatusCode.OK)
            {
                Content = new StringContent(
                    responses.TryDequeue(out var body) ? body : "{}",
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }

    private sealed record RecordedRequest(
        HttpMethod Method,
        string Path,
        string Query,
        string Body,
        string? ContentType);
}
