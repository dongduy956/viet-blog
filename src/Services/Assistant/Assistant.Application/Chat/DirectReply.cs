using Microsoft.Extensions.AI;

namespace Assistant.Application.Chat;

/// <summary>
/// The model has to pick a tool before it may write, because small models otherwise recommend posts they made up.
/// This is the choice for messages that need no data.
/// </summary>
public static class DirectReply
{
    public const string ToolName = "reply_without_lookup";

    private static readonly AIFunction Tool = AIFunctionFactory.Create(
        () => "Nothing was looked up, so do not name, describe or recommend any post. Reply to the person in a sentence or two.",
        ToolName,
        "Use only for greetings, thanks, small talk, questions about yourself and requests that are not about VietBlog. " +
        "Do not use it when the person wants something to read, is bored or sad, or asks for a recommendation.");

    public static ChatOptions OptionsFor(IEnumerable<AITool> tools) =>
        new() { Tools = [.. tools, Tool], ToolMode = ChatToolMode.RequireAny };
}
