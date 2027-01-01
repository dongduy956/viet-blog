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

    [FactDebugOnly]
    public async Task selects_expected_tools()
    {
        await using var mcp = await host.ConnectAsync();
        var chatOptions = DirectReply.OptionsFor(await mcp.ListToolsAsync());
        using var client = AiClientFactory.Create(ai_live_test.LiveOptions());
        using var slots = new SemaphoreSlim(MaxConcurrentQuestions);

        var mistakes = (await Task.WhenAll(LoadCases().Select(async sample =>
        {
            await slots.WaitAsync();
            try
            {
                return FindMistake(sample, await AskAsync(client, sample, chatOptions));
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
    private static async Task<ChatResponse> AskAsync(IChatClient client, ToolSelectionCase sample, ChatOptions options)
    {
        List<ChatMessage> messages =
        [
            new(ChatRole.System, SystemPrompt.For(DateTimeOffset.UtcNow, "vi")),
            .. (sample.History ?? []).Select(turn =>
                new ChatMessage(turn.Role == "user" ? ChatRole.User : ChatRole.Assistant, turn.Text)),
            new(ChatRole.User, sample.Question)
        ];
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await client.GetResponseAsync(messages, options);
            }
            catch (Exception exception) when (attempt < MaxAttempts && AiErrors.IsQuotaExceeded(exception))
            {
                await Task.Delay(TimeSpan.FromSeconds(15 * attempt));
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
        actual ??= name switch { "period" => "all", "limit" => "5", _ => string.Empty };
        return name == "keyword"
            ? actual.Contains(expected, StringComparison.OrdinalIgnoreCase)
            : actual == expected;
    }

    private static string Describe(IEnumerable<FunctionCallContent> calls) =>
        string.Join(", ", calls.Select(call => $"{call.Name} {JsonSerializer.Serialize(call.Arguments)}")) is { Length: > 0 } text
            ? text
            : "no tool";

    private static List<ToolSelectionCase> LoadCases() => JsonSerializer.Deserialize<List<ToolSelectionCase>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assistant", "tool_selection_cases.json")),
        JsonSerializerOptions.Web)!;
}
