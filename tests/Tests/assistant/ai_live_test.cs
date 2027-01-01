using Assistant.Application.Ai;
using Assistant.Application.Chat;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;

namespace Tests;

public class ai_live_test
{
    // Reads the same places as the Assistant service does when it is started from the debugger.
    internal static AiOptions LiveOptions()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "App.slnx"))) root = root.Parent;
        Assert.NotNull(root);

        var options = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(root.FullName, "src", "Services", "Assistant", "Assistant.Grpc", "appsettings.json"))
            .AddInMemoryCollection(ReadEnvFile(Path.Combine(root.FullName, ".env")))
            .AddEnvironmentVariables()
            .Build()
            .GetSection(AiOptions.SectionName).Get<AiOptions>();

        Assert.True(options?.IsConfigured, "Set Ai__ApiKey in .env to run this test");
        return options!;
    }

    private static Dictionary<string, string?> ReadEnvFile(string path) =>
        !File.Exists(path) ? [] : File.ReadLines(path)
            .Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length == 2 && !parts[0].StartsWith('#'))
            .GroupBy(parts => parts[0].Replace("__", ":"), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, string? (group) => group.Last()[1].Trim('"', '\''), StringComparer.OrdinalIgnoreCase);

    // The question is in the other language, so only the chosen interface language can decide the answer.
    [FactDebugOnly]
    public async Task answers_in_the_chosen_language()
    {
        using var client = AiClientFactory.Create(LiveOptions());

        var vietnamese = await AskAsync(client, "vi", "What can you help me with on this site?");
        var english = await AskAsync(client, "en", "Bạn giúp được gì cho mình trên trang này?");

        Assert.Matches("[ăâđêôơưạảấầậắằặẹếềệịọốồộớờợụứừự]", vietnamese);
        Assert.DoesNotMatch("[ăâđêôơưạảấầậắằặẹếềệịọốồộớờợụứừự]", english);
    }

    private static async Task<string> AskAsync(IChatClient client, string locale, string question) =>
        (await client.GetResponseAsync(
        [
            new ChatMessage(ChatRole.System, SystemPrompt.For(DateTimeOffset.UtcNow, locale, AskerKind.Guest)),
            new ChatMessage(ChatRole.User, question)
        ])).Text;

    // Gemini rejects a second tool round when the thought signature of the first one is lost.
    [FactDebugOnly]
    public async Task gemini_keeps_context_across_two_dependent_tool_calls()
    {
        long? requestedAuthor = null;
        var tools = new AITool[]
        {
            AIFunctionFactory.Create((string name) => new { authorId = 731 }, "find_author",
                "Tìm mã tác giả theo tên."),
            AIFunctionFactory.Create((long authorId) =>
            {
                requestedAuthor = authorId;
                return new { count = 48 };
            }, "count_posts", "Đếm số bài viết theo mã tác giả. Phải có mã từ find_author.")
        };
        using var client = new FunctionInvokingChatClient(AiClientFactory.Create(LiveOptions()));

        var response = await client.GetStreamingResponseAsync("Tác giả Lan có bao nhiêu bài?",
            new ChatOptions { Tools = tools }).ToChatResponseAsync();

        Assert.Equal(731, requestedAuthor);
        Assert.Contains("48", response.Text);
    }
}
