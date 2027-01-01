using System.Diagnostics;
using System.Text.Json;
using Contracts.Protos.Assistant;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Assistant.Application.Chat;

public sealed class McpToolSessionFactory(
    IHttpClientFactory httpClients,
    IOptions<AssistantOptions> options,
    ILogger<McpToolSession> logger)
{
    public const string HttpClientName = "mcp";

    /// <summary>Connects as the person asking, so the server only offers tools that person may use.</summary>
    public async Task<McpToolSession> OpenAsync(string? bearerToken, string locale, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string> { ["Accept-Language"] = locale };
        if (!string.IsNullOrEmpty(bearerToken)) headers["Authorization"] = $"Bearer {bearerToken}";
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(options.Value.McpEndpoint),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = headers
            },
            httpClients.CreateClient(HttpClientName),
            ownsHttpClient: true);
        var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
        try
        {
            // The only place that decides which tools the model sees. Narrow by group here once the list grows.
            return new McpToolSession(client, [.. await client.ListToolsAsync(cancellationToken: cancellationToken)], logger);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }
}

public sealed class McpToolSession(McpClient client, IReadOnlyList<AITool> tools, ILogger logger) : IAsyncDisposable
{
    private const int MaxReferences = 5;
    private const string ToolFailed = "This tool is unavailable right now.";

    public IReadOnlyList<AITool> Tools { get; } = tools;

    /// <summary>Links from the last tool call, empty when it failed.</summary>
    public IReadOnlyList<AssistantReference> References { get; private set; } = [];

    public async ValueTask<object?> InvokeAsync(FunctionInvocationContext context, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var succeeded = false;
        References = [];
        if (context.Function is not McpClientTool tool)
            return await context.Function.InvokeAsync(context.Arguments, cancellationToken);
        try
        {
            var result = await tool.CallAsync(
                context.Arguments, cancellationToken: cancellationToken);
            // Tools word their own errors for the model; anything unexpected is already hidden by the MCP server.
            if (result.IsError == true) return TextOf(result) is { Length: > 0 } message ? message : ToolFailed;

            succeeded = true;
            if (result.StructuredContent is not { } content) return TextOf(result);
            var json = JsonSerializer.SerializeToElement(content);
            References = ReadReferences(json);
            return json.TryGetProperty("data", out var data) ? data : json;
        }
        catch (McpException)
        {
            return ToolFailed;
        }
        finally
        {
            logger.LogInformation("Assistant tool {Tool} finished in {ElapsedMs} ms, success: {Succeeded}",
                context.Function.Name, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds, succeeded);
        }
    }

    public ValueTask DisposeAsync() => client.DisposeAsync();

    public static bool IsInternalUrl(string? url) =>
        url is { Length: > 1 } && url[0] == '/' && url[1] is not ('/' or '\\');

    private static string TextOf(CallToolResult result) =>
        string.Join("\n", result.Content.OfType<TextContentBlock>().Select(block => block.Text));

    private static IReadOnlyList<AssistantReference> ReadReferences(JsonElement content)
    {
        if (content.ValueKind != JsonValueKind.Object ||
            !content.TryGetProperty("references", out var references) || references.ValueKind != JsonValueKind.Array)
            return [];

        return references.EnumerateArray()
            .Select(item => new AssistantReference
            {
                Title = Read(item, "title"),
                Url = Read(item, "url"),
                Detail = Read(item, "detail")
            })
            .Where(reference => reference.Title.Length > 0 && IsInternalUrl(reference.Url))
            .Take(MaxReferences)
            .ToList();
    }

    private static string Read(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : string.Empty;
}
