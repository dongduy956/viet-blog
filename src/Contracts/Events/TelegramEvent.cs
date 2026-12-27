namespace Contracts.Events;

public static class TelegramEventTopics
{
    public const string Message = "event_telegram";
}

public sealed record TelegramEvent(
    string EventId,
    long TelegramUserId,
    string Text,
    DateTime CreatedAtUtc,
    long BroadcastId,
    int Position);
