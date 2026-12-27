using System.Net.Http.Json;
using System.Text.Json;
using Notification.Domain.Interfaces;
using Notification.Infrastructure.Configurations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Notification.Infrastructure.Messaging;

public sealed class TelegramBotApiClient : ITelegramBotClient, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly TelegramOptions options;
    private readonly ILogger<TelegramBotApiClient> logger;
    private readonly HttpClient httpClient = new()
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    public TelegramBotApiClient(
        IOptions<TelegramOptions> options,
        ILogger<TelegramBotApiClient> logger)
    {
        this.options = options.Value;
        this.logger = logger;
    }

    public async Task<IReadOnlyList<TelegramBotUpdate>> GetUpdatesAsync(
        long offset,
        int timeoutSeconds,
        CancellationToken cancellationToken = default)
    {
        var response = await PostAsync<List<TelegramUpdate>>(
            "getUpdates",
            new TelegramGetUpdatesRequest(
                offset,
                Math.Clamp(timeoutSeconds, 1, 50),
                ["message", "my_chat_member"]),
            cancellationToken);
        return response.Select(ToDomain).ToArray();
    }

    public async Task<long> SendMessageAsync(
        long chatId,
        string text,
        CancellationToken cancellationToken = default)
    {
        if (chatId <= 0)
            throw new ArgumentOutOfRangeException(nameof(chatId));
        if (string.IsNullOrWhiteSpace(text) || text.Length > 4096)
            throw new ArgumentException(
                "Telegram message must contain between 1 and 4096 characters.",
                nameof(text));

        var sent = await PostAsync<TelegramSentMessage>(
            "sendMessage",
            new TelegramSendMessageRequest(chatId, text, new { is_disabled = true }),
            cancellationToken);
        return sent.MessageId;
    }

    public void Dispose() => httpClient.Dispose();

    private async Task<T> PostAsync<T>(
        string method,
        object payload,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            BuildMethodUri(method))
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var envelope = await response.Content.ReadFromJsonAsync<TelegramApiResponse<T>>(
            JsonOptions,
            cancellationToken);
        if (!response.IsSuccessStatusCode || envelope is not { Ok: true, Result: not null })
            throw CreateException(method, response.StatusCode, envelope);

        return envelope.Result;
    }

    private Uri BuildMethodUri(string method) => new(
        $"https://api.telegram.org/bot{options.BotToken.Trim()}/{method}",
        UriKind.Absolute);

    private void EnsureConfigured()
    {
        if (!string.IsNullOrWhiteSpace(options.BotToken)) return;

        logger.LogError("Telegram bot token is not configured.");
        throw new InvalidOperationException("Telegram bot token is not configured.");
    }

    private static TelegramBotApiException CreateException<T>(
        string method,
        System.Net.HttpStatusCode statusCode,
        TelegramApiResponse<T>? response) => new(
        response?.Description ?? $"Telegram Bot API method '{method}' failed.",
        response?.ErrorCode ?? (int)statusCode);

    private static TelegramBotUpdate ToDomain(TelegramUpdate update) => new(
        update.UpdateId,
        update.Message == null
            ? null
            : new TelegramBotMessage(
                update.Message.MessageId,
                update.Message.From == null ? null : ToDomain(update.Message.From),
                ToDomain(update.Message.Chat),
                update.Message.Text,
                update.Message.ReplyToMessage?.MessageId),
        update.MyChatMember == null
            ? null
            : new TelegramBotChatMemberUpdate(
                ToDomain(update.MyChatMember.Chat),
                ToDomain(update.MyChatMember.From),
                update.MyChatMember.NewChatMember.Status));

    private static TelegramBotUser ToDomain(TelegramUser user) => new(
        user.Id,
        user.IsBot,
        user.Username,
        user.FirstName,
        user.LastName,
        user.LanguageCode);

    private static TelegramBotChat ToDomain(TelegramChat chat) =>
        new(chat.Id, chat.Type);

    private sealed record TelegramGetUpdatesRequest(
        long Offset,
        int Timeout,
        IReadOnlyList<string> AllowedUpdates);

    private sealed record TelegramSendMessageRequest(long ChatId, string Text, object LinkPreviewOptions);
    private sealed record TelegramSentMessage(long MessageId);

    private sealed record TelegramApiResponse<T>(
        bool Ok,
        T? Result,
        int? ErrorCode,
        string? Description);

    private sealed record TelegramUpdate(
        long UpdateId,
        TelegramMessage? Message,
        TelegramChatMemberUpdate? MyChatMember);

    private sealed record TelegramMessage(
        long MessageId,
        TelegramUser? From,
        TelegramChat Chat,
        string? Text,
        TelegramSentMessage? ReplyToMessage);

    private sealed record TelegramUser(
        long Id,
        bool IsBot,
        string? Username,
        string? FirstName,
        string? LastName,
        string? LanguageCode);

    private sealed record TelegramChat(long Id, string Type);

    private sealed record TelegramChatMemberUpdate(
        TelegramChat Chat,
        TelegramUser From,
        TelegramChatMember NewChatMember);

    private sealed record TelegramChatMember(string Status);
}

public sealed class TelegramBotApiException : Exception
{
    public TelegramBotApiException(string message, int errorCode) : base(message)
    {
        ErrorCode = errorCode;
        IsRecipientUnavailable = errorCode == 403 ||
            errorCode == 400 &&
            (message.Contains("chat not found", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("user is deactivated", StringComparison.OrdinalIgnoreCase));
    }

    public int ErrorCode { get; }
    public bool IsRecipientUnavailable { get; }
}
