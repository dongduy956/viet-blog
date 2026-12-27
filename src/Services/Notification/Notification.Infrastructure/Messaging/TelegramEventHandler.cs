using System.Text.Json;
using Contracts.Events;
using Notification.Domain.Interfaces;
using KafkaFlow;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Notification.Infrastructure.Messaging;

public sealed class TelegramEventHandler(
    ITelegramBotClient botClient,
    IServiceScopeFactory scopeFactory,
    ILogger<TelegramEventHandler> logger) : IMessageHandler<byte[]>
{
    public async Task Handle(IMessageContext context, byte[] message)
    {
        var telegramEvent = JsonSerializer.Deserialize<TelegramEvent>(message)
            ?? throw new InvalidOperationException("Invalid Telegram event payload.");

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<BroadcastDeliverySender>();
            await sender.SendAsync(telegramEvent.BroadcastId, telegramEvent.Position,
                telegramEvent.TelegramUserId, telegramEvent.Text,
                async text => await botClient.SendMessageAsync(telegramEvent.TelegramUserId, text));
        }
        catch (TelegramBotApiException exception) when (exception.IsRecipientUnavailable)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<INotificationUnitOfWork>();
            var subscription = await unitOfWork.TelegramSubscriptions.GetByTelegramUserIdAsync(
                telegramEvent.TelegramUserId);
            if (subscription is { IsActive: true })
            {
                var now = DateTime.UtcNow;
                subscription.IsActive = false;
                subscription.UnsubscribedAt = now;
                subscription.UpdatedAt = now;
                await unitOfWork.SaveChangesAsync();
            }

            logger.LogInformation(
                "Telegram user {TelegramUserId} is no longer reachable and was deactivated",
                telegramEvent.TelegramUserId);
        }
    }
}
