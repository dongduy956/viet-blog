using System.Text.Json;
using Contracts.Events;
using KafkaFlow.Producers;
using Notification.Domain.Interfaces;

namespace Notification.Infrastructure.Messaging;

/// <summary>Through Kafka like every other mail, so that a slow mail server does not delay the person.</summary>
public sealed class NotificationMailPublisher(IProducerAccessor producers) : INotificationMailPublisher
{
    public const string ProducerName = "notification-mail-producer";

    public Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default) =>
        producers.GetProducer(ProducerName)
            .ProduceAsync(mailEvent.RecipientEmail, JsonSerializer.SerializeToUtf8Bytes(mailEvent));
}

public sealed class NullNotificationMailPublisher : INotificationMailPublisher
{
    public Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
