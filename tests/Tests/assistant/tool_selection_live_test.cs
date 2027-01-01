using System.Reflection;
using System.Text.Json;
using Assistant.Application.Ai;
using Assistant.Application.Chat;
using Assistant.Application.Tools.Posts;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;
using Xunit.Abstractions;

namespace Tests;

public sealed record ToolSelectionTurn(string Role, string Text);

public sealed record ToolSelectionCase(
    string Question,
    string? Tool,
    // member = signed in without a permission, staff = every permission. A guest otherwise.
    string? As = null,
    IReadOnlyDictionary<string, string>? Arguments = null,
    IReadOnlyList<ToolSelectionTurn>? History = null);

[Collection("assistant_api")]
public class tool_selection_live_test(host_assistant host, ITestOutputHelper output)
{
    private const double RequiredAccuracy = 0.9;
    private const int MaxConcurrentQuestions = 3;
    private const int MaxAttempts = 5;

    // A new tool without sample questions would never be checked against a real model.
    [Fact]
    public void every_tool_has_at_least_four_sample_questions()
    {
        var tools = typeof(PostTools).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods())
            .Select(method => method.GetCustomAttribute<McpServerToolAttribute>()?.Name)
            .OfType<string>()
            .ToList();
        var cases = LoadCases();

        Assert.NotEmpty(tools);
        Assert.All(tools, tool => Assert.True(cases.Count(sample => sample.Tool == tool) >= 4, tool));
        Assert.All(cases, sample => Assert.True(sample.Tool == null || tools.Contains(sample.Tool), sample.Question));
    }

    // Set ASSISTANT_LIVE_TOOLS to a list like "posts_search,topics_list" to ask about those tools only.
    [FactDebugOnly]
    public async Task selects_expected_tools()
    {
        var asked = Environment.GetEnvironmentVariable("ASSISTANT_LIVE_TOOLS")?.Split(',');
        var cases = LoadCases().Where(sample => asked == null || asked.Contains(sample.Tool ?? "none")).ToList();
        var askers = new Dictionary<string, (AskerKind Kind, ChatOptions Options)>();
        foreach (var (name, token) in new[]
                 {
                     ("guest", null), ("member", host_assistant.CreateToken()),
                     ("staff", host_assistant.CreateToken(host_assistant.AllPermissions))
                 })
        {
            await using var mcp = await host.ConnectAsync(token);
            var tools = (await mcp.ListToolsAsync()).Where(tool => tool.Name != "test_secret").ToList();
            askers[name] = (McpToolSession.AskerOf(tools.Select(tool => tool.Name)), DirectReply.OptionsFor(tools));
        }
        using var client = AiClientFactory.Create(ai_live_test.LiveOptions());
        using var slots = new SemaphoreSlim(MaxConcurrentQuestions);

        var mistakes = (await Task.WhenAll(cases.Select(async sample =>
        {
            await slots.WaitAsync();
            try
            {
                return FindMistake(sample, await AskAsync(client, sample, askers[sample.As ?? "guest"]));
            }
            catch (Exception exception)
            {
                return $"{sample.Question}: no answer, {exception.Message}";
            }
            finally
            {
                slots.Release();
            }
        }))).ToList();

        foreach (var mistake in mistakes.OfType<string>()) output.WriteLine(mistake);
        var accuracy = mistakes.Count(mistake => mistake == null) / (double)mistakes.Count;
        output.WriteLine($"Accuracy: {accuracy:P0}");
        Assert.True(accuracy >= RequiredAccuracy,
            $"Accuracy {accuracy:P0}:\n{string.Join('\n', mistakes.OfType<string>())}");
    }

    // Only the first answer matters here, so each question costs one request of the free quota.
    private static async Task<ChatResponse> AskAsync(IChatClient client, ToolSelectionCase sample, (AskerKind Kind, ChatOptions Options) asker)
    {
        List<ChatMessage> messages =
        [
            new(ChatRole.System, SystemPrompt.For(DateTimeOffset.UtcNow, "vi", asker.Kind)),
            .. (sample.History ?? []).Select(turn =>
                new ChatMessage(turn.Role == "user" ? ChatRole.User : ChatRole.Assistant, turn.Text)),
            new(ChatRole.User, sample.Question)
        ];
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await client.GetResponseAsync(messages, asker.Options);
            }
            // The provider refuses requests for a moment when it is busy. That says nothing about the tools.
            catch (Exception exception) when (attempt < MaxAttempts)
            {
                await Task.Delay(TimeSpan.FromSeconds(AiErrors.IsQuotaExceeded(exception) ? 15 * attempt : 3 * attempt));
            }
        }
    }

    private static string? FindMistake(ToolSelectionCase sample, ChatResponse response)
    {
        var calls = response.Messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>()
            .Where(call => call.Name != DirectReply.ToolName).ToList();
        if (sample.Tool == null)
            return calls.Count == 0 ? null : $"{sample.Question}: expected no tool, got {Describe(calls)}";
        var correct = calls.Any(call => call.Name == sample.Tool &&
            (sample.Arguments ?? new Dictionary<string, string>()).All(expected => Matches(call, expected.Key, expected.Value)));
        return correct ? null
            : $"{sample.Question}: expected {sample.Tool} {JsonSerializer.Serialize(sample.Arguments)}, got {Describe(calls)}";
    }

    private static bool Matches(FunctionCallContent call, string name, string expected)
    {
        var actual = call.Arguments?.TryGetValue(name, out var value) == true ? value?.ToString() : null;
        // Leaving these out is correct when the question asks for the default.
        actual ??= name switch
        {
            "period" => "all", "limit" => "5", "metric" => "comments", "sort" => call.Name == "admin_media" ? "newest" : "posts",
            "kind" => call.Name switch { "my_library" => "saved", "my_follows" => "following", _ => "categories" },
            "area" => "content", "channel" => "newsletter",
            "saved" or "following" => "true",
            "status" => call.Name switch { "admin_posts_create" => "draft", "admin_comments_moderate" => "pending", _ => string.Empty },
            _ => string.Empty
        };
        return name is "keyword" or "author"
            ? actual.Contains(expected, StringComparison.OrdinalIgnoreCase)
            : string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    }

    private static string Describe(IEnumerable<FunctionCallContent> calls) =>
        string.Join(", ", calls.Select(call => $"{call.Name} {JsonSerializer.Serialize(call.Arguments)}")) is { Length: > 0 } text
            ? text
            : "no tool";

    private static List<ToolSelectionCase> LoadCases() => JsonSerializer.Deserialize<List<ToolSelectionCase>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assistant", "tool_selection_cases.json")),
        JsonSerializerOptions.Web)!;
}
