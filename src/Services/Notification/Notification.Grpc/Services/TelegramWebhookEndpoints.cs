using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Notification.Domain.Interfaces;
using Notification.Infrastructure.Configurations;
using Microsoft.Extensions.Options;

namespace Notification.Grpc.Services;

public static class TelegramWebhookEndpoints
{
    public const string Route = "/webhooks/telegram";
    public const string SecretHeaderName = "X-Telegram-Bot-Api-Secret-Token";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public static IEndpointRouteBuilder MapTelegramWebhook(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(Route, HandleAsync);
        return endpoints;
    }

    private static async Task<IResult> HandleAsync(
        HttpRequest request,
        TelegramUpdateProcessor updateProcessor,
        IOptions<TelegramOptions> options,
        CancellationToken cancellationToken)
    {
        if (!HasValidSecret(request, options.Value.WebhookSecretToken))
            return Results.Unauthorized();

        TelegramWebhookUpdate? payload;
        try
        {
            payload = await JsonSerializer.DeserializeAsync<TelegramWebhookUpdate>(
                request.Body,
                JsonOptions,
                cancellationToken);
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }

        var update = payload?.ToDomain();
        if (update == null) return Results.BadRequest();

        await updateProcessor.ProcessAsync(update, cancellationToken);
        return Results.Ok();
    }

    private static bool HasValidSecret(HttpRequest request, string expectedSecret)
    {
        if (!request.Headers.TryGetValue(SecretHeaderName, out var values) || values.Count != 1)
            return false;

        var suppliedSecret = values[0];
        if (suppliedSecret == null) return false;

        var expectedBytes = Encoding.UTF8.GetBytes(expectedSecret);
        var suppliedBytes = Encoding.UTF8.GetBytes(suppliedSecret);
        return CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
    }

    private sealed record TelegramWebhookUpdate(
        long? UpdateId,
        TelegramWebhookMessage? Message,
        TelegramWebhookChatMemberUpdate? MyChatMember)
    {
        public TelegramBotUpdate? ToDomain()
        {
            if (UpdateId is not >= 0) return null;

            TelegramBotMessage? message = null;
            if (Message != null)
            {
                var chat = Message.Chat?.ToDomain();
                if (chat == null) return null;

                message = new TelegramBotMessage(
                    Message.MessageId,
                    Message.From?.ToDomain(),
                    chat,
                    Message.Text,
                    Message.ReplyToMessage?.MessageId);
            }

            TelegramBotChatMemberUpdate? membership = null;
            if (MyChatMember != null)
            {
                var chat = MyChatMember.Chat?.ToDomain();
                var from = MyChatMember.From?.ToDomain();
                var status = MyChatMember.NewChatMember?.Status;
                if (chat == null || from == null || string.IsNullOrWhiteSpace(status)) return null;

                membership = new TelegramBotChatMemberUpdate(chat, from, status);
            }

            return new TelegramBotUpdate(UpdateId.Value, message, membership);
        }
    }

    private sealed record TelegramWebhookMessage(
        long MessageId,
        TelegramWebhookUser? From,
        TelegramWebhookChat? Chat,
        string? Text,
        ReplyTarget? ReplyToMessage);

    private sealed record ReplyTarget(long MessageId);

    private sealed record TelegramWebhookUser(
        long Id,
        bool IsBot,
        string? Username,
        string? FirstName,
        string? LastName,
        string? LanguageCode)
    {
        public TelegramBotUser ToDomain() =>
            new(Id, IsBot, Username, FirstName, LastName, LanguageCode);
    }

    private sealed record TelegramWebhookChat(long Id, string? Type)
    {
        public TelegramBotChat? ToDomain() =>
            string.IsNullOrWhiteSpace(Type) ? null : new TelegramBotChat(Id, Type);
    }

    private sealed record TelegramWebhookChatMemberUpdate(
        TelegramWebhookChat? Chat,
        TelegramWebhookUser? From,
        TelegramWebhookChatMember? NewChatMember);

    private sealed record TelegramWebhookChatMember(string? Status);
}
