namespace Notification.Domain.Interfaces;

public interface ITelegramBotClient
{
    Task<IReadOnlyList<TelegramBotUpdate>> GetUpdatesAsync(
        long offset,
        int timeoutSeconds,
        CancellationToken cancellationToken = default);

    Task<long> SendMessageAsync(
        long telegramUserId,
        string text,
        CancellationToken cancellationToken = default);
}

public sealed record TelegramBotUpdate(
    long UpdateId,
    TelegramBotMessage? Message,
    TelegramBotChatMemberUpdate? MyChatMember);

public sealed record TelegramBotMessage(
    long MessageId,
    TelegramBotUser? From,
    TelegramBotChat Chat,
    string? Text,
    long? ReplyToMessageId = null);

public sealed record TelegramBotUser(
    long Id,
    bool IsBot,
    string? Username,
    string? FirstName,
    string? LastName,
    string? LanguageCode);

public sealed record TelegramBotChat(
    long Id,
    string Type);

public sealed record TelegramBotChatMemberUpdate(
    TelegramBotChat Chat,
    TelegramBotUser From,
    string NewStatus);
