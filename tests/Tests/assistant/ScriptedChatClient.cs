using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Tests;

/// <summary>Plays the model's side of a conversation and records what the model was shown.</summary>
public sealed class ScriptedChatClient : IChatClient
{
    public sealed record Call(List<ChatMessage> Messages, List<string> Tools, ChatToolMode? ToolMode);

    public List<Call> Calls { get; } = [];
    public Queue<Func<Call, CancellationToken, Task<ChatMessage>>> Script { get; } = new();
    public Func<Call, CancellationToken, Task<ChatMessage>>? Fallback { get; set; }

    /// <summary>Awaited before every piece after the first.</summary>
    public Func<Task> BeforeNextPiece { get; set; } = () => Task.CompletedTask;

    public void Reset()
    {
        Calls.Clear();
        Script.Clear();
        Fallback = null;
        BeforeNextPiece = () => Task.CompletedTask;
    }

    public ScriptedChatClient Says(string text)
    {
        Script.Enqueue((_, _) => Task.FromResult(new ChatMessage(ChatRole.Assistant, text)));
        return this;
    }

    /// <summary>Sends the text in pieces and lets the test decide when the model may go on.</summary>
    public ScriptedChatClient Streams(params string[] pieces)
    {
        Script.Enqueue((_, _) => Task.FromResult(new ChatMessage(ChatRole.Assistant,
            [.. pieces.Select(piece => new TextContent(piece))])));
        return this;
    }

    public ScriptedChatClient Uses(string tool, Dictionary<string, object?>? arguments = null)
    {
        Script.Enqueue((_, _) => Task.FromResult(ToolCall(tool, arguments)));
        return this;
    }

    public ScriptedChatClient Fails(Exception exception)
    {
        Script.Enqueue((_, _) => Task.FromException<ChatMessage>(exception));
        return this;
    }

    public static ChatMessage ToolCall(string tool, Dictionary<string, object?>? arguments = null) =>
        new(ChatRole.Assistant, [new FunctionCallContent(Guid.NewGuid().ToString("N"), tool, arguments ?? [])]);

    /// <summary>Everything the model has been sent, including tool results.</summary>
    public string Transcript => string.Join("\n", Calls.SelectMany(call => call.Messages).SelectMany(message => message.Contents)
        .Select(content => content switch
        {
            TextContent text => text.Text,
            FunctionResultContent result => result.Result?.ToString(),
            _ => string.Empty
        }));

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var call = new Call(messages.ToList(), options?.Tools?.Select(tool => tool.Name).ToList() ?? [], options?.ToolMode);
        Calls.Add(call);
        var next = Script.Count > 0 ? Script.Dequeue() : Fallback ?? throw new InvalidOperationException("The script has ended.");
        return new ChatResponse(await next(call, cancellationToken));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken);
        var first = true;
        foreach (var content in response.Messages.Single().Contents)
        {
            if (!first) await BeforeNextPiece();
            first = false;
            yield return new ChatResponseUpdate(ChatRole.Assistant, [content]);
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
