using System.Text.Json;
using Contracts.Events;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using KafkaFlow;
using KafkaFlow.Producers;

namespace Jobs.Infrastructure.Broadcasts;

public sealed class EmailBroadcastChannelPublisher(
    IProducerAccessor producerAccessor) : IBroadcastChannelPublisher
{
    public const string ProducerName = "broadcast-mail-event-producer";

    public BroadcastChannel Channel => BroadcastChannel.Email;

    public Task PublishAsync(
        BroadcastMessage message,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var mailEvent = new MailEvent(
            Guid.NewGuid().ToString("N"),
            MailEventActions.Broadcast,
            message.Address,
            message.DisplayName ?? string.Empty,
            DateTime.UtcNow,
            new BroadcastMailData(message.Subject, message.Content,
                message.BroadcastId, message.Position));
        var payload = JsonSerializer.SerializeToUtf8Bytes(mailEvent);
        return producerAccessor.GetProducer(ProducerName)
            .ProduceAsync(message.Address, payload);
    }
}
