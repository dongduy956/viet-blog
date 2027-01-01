using Assistant.Application.Ai;
using Contracts.Protos.Assistant;
using Contracts.Results;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Assistant.Application.Chat;

public sealed class AssistantChatService(
    IServiceProvider services,
    McpToolSessionFactory toolSessions,
    DailyQuestionCounter dailyQuestions,
    TimeProvider time,
    IOptions<AssistantOptions> options,
    IOptions<AiOptions> aiOptions,
    ILogger<AssistantChatService> logger)
{
    private const int MaxQuestionLength = 2000;
    private const int MaxHistoryTurns = 6;
    private const int MaxTurnLength = 2000;
    private const int MaxModelCalls = 6;

    public bool IsAvailable => options.Value.Enabled && aiOptions.Value.IsConfigured;

    /// <summary>Sends the answer in parts while the model writes it. Returns the reason when it could not be completed.</summary>
    public async Task<ServiceError?> AskAsync(
        AssistantQuestion request,
        string? bearerToken,
        Func<AssistantAnswerPart, Task> send,
        CancellationToken cancellationToken)
    {
        if (!IsAvailable) return Unavailable();
        var question = request.Message.Trim();
        if (question.Length is 0 or > MaxQuestionLength)
            return ServiceError.Validation(
                $"Question must contain 1 to {MaxQuestionLength} characters.", "message", "invalid_question");
        if (!dailyQuestions.TryTake()) return QuotaExceeded();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
        try
        {
            var locale = request.Locale == "en" ? "en" : "vi";
            await using var session = await toolSessions.OpenAsync(bearerToken, locale, timeout.Token);
            // The model client is shared, so the wrapper created for this question must not be disposed.
            var client = new FunctionInvokingChatClient(services.GetRequiredService<IChatClient>())
            {
                MaximumIterationsPerRequest = MaxModelCalls - 1,
                FunctionInvoker = session.InvokeAsync
            };
            var usage = new UsageDetails();
            var answerStarted = false;
            var textBeforeTool = false;
            await foreach (var update in client.GetStreamingResponseAsync(
                               BuildMessages(request.History, question, locale, session.Asker),
                               DirectReply.OptionsFor(session.Tools),
                               timeout.Token))
            {
                foreach (var content in update.Contents)
                {
                    switch (content)
                    {
                        case UsageContent { Details: var details }:
                            usage.Add(details);
                            break;
                        case FunctionCallContent:
                            // Whatever was written so far only announced the tool call.
                            textBeforeTool |= answerStarted;
                            answerStarted = false;
                            break;
                        case TextContent { Text: { Length: > 0 } text }:
                            if (!answerStarted) text = text.TrimStart();
                            if (text.Length == 0) break;
                            await send(new AssistantAnswerPart { Text = text, Restart = textBeforeTool });
                            answerStarted = true;
                            textBeforeTool = false;
                            break;
                    }
                }
            }
            logger.LogInformation("Assistant answered with {InputTokens} input and {OutputTokens} output tokens",
                usage.InputTokenCount, usage.OutputTokenCount);

            // The cards say everything about a prepared change, also when the model wrote nothing.
            if (!answerStarted && session.Actions.Count == 0) return Unavailable();
            await send(new AssistantAnswerPart
            {
                Done = true,
                Restart = textBeforeTool,
                References = { session.References },
                Actions = { session.Actions }
            });
            return null;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            var quotaExceeded = AiErrors.IsQuotaExceeded(exception);
            // Only the type is logged: provider messages may repeat what the person asked.
            logger.LogWarning("Assistant failed with {ErrorType}, quota exceeded: {QuotaExceeded}",
                exception.GetType().Name, quotaExceeded);
            return quotaExceeded ? QuotaExceeded() : Unavailable();
        }
    }

    private List<ChatMessage> BuildMessages(IEnumerable<AssistantTurn> history, string question, string locale, AskerKind asker)
    {
        var turns = history
            .Where(turn => turn.Role is "user" or "assistant" && !string.IsNullOrWhiteSpace(turn.Text))
            .TakeLast(MaxHistoryTurns)
            .SkipWhile(turn => turn.Role == "assistant")
            .Select(turn => new ChatMessage(
                turn.Role == "user" ? ChatRole.User : ChatRole.Assistant,
                turn.Text.Length > MaxTurnLength ? turn.Text[..MaxTurnLength] : turn.Text));
        return [new(ChatRole.System, SystemPrompt.For(time.GetUtcNow(), locale, asker)), .. turns, new(ChatRole.User, question)];
    }

    private static ServiceError QuotaExceeded() =>
        new(402, "assistant_quota_exceeded", "The assistant has used up its quota.");

    private static ServiceError Unavailable() =>
        new(502, "assistant_unavailable", "The assistant is unavailable.");
}
