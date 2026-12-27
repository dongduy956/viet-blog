using System.Globalization;
using System.Text.Json;
using Contracts.Events;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using KafkaFlow;
using KafkaFlow.Producers;

namespace Jobs.Infrastructure.Broadcasts;

public sealed class TelegramBroadcastChannelPublisher(
    IProducerAccessor producerAccessor) : IBroadcastChannelPublisher
{
    public const string ProducerName = "broadcast-telegram-event-producer";

    public BroadcastChannel Channel => BroadcastChannel.Telegram;

    public Task PublishAsync(
        BroadcastMessage message,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!long.TryParse(
                message.Address,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var telegramUserId) || telegramUserId <= 0)
        {
            throw new InvalidOperationException("Telegram recipient user ID is invalid.");
        }

        var text = $"{message.Subject.Trim()}\n\n{message.Content.Trim()}";
        if (text.Length is 0 or > 4096)
            throw new InvalidOperationException("Telegram message exceeds 4096 characters.");

        var telegramEvent = new TelegramEvent(
            Guid.NewGuid().ToString("N"),
            telegramUserId,
            text,
            DateTime.UtcNow,
            message.BroadcastId,
            message.Position);
        var payload = JsonSerializer.SerializeToUtf8Bytes(telegramEvent);
        return producerAccessor.GetProducer(ProducerName)
            .ProduceAsync(telegramUserId.ToString(CultureInfo.InvariantCulture), payload);
    }
}
