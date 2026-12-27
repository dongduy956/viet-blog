namespace Notification.Application.Models;

public sealed record TelegramSubscriberRegistration(
    long TelegramUserId,
    string? TelegramUsername,
    string? FirstName,
    string? LastName,
    string? LanguageCode,
    string? ConnectToken = null);

public sealed record TelegramSubscriptionChange(
    long SubscriptionId,
    bool AlreadySubscribed,
    DateTime SubscribedAt,
    long? UserId,
    bool ConnectTokenAccepted,
    bool ConnectTokenInvalid);
