using System.Text.Json;
using Contracts.Events;
using KafkaFlow.Producers;
using Post.Domain.Interfaces;

namespace Post.Infrastructure.Messaging;

public sealed class ReaderNotificationPublisher(IProducerAccessor producerAccessor) : IReaderNotificationPublisher
{
    public const string ProducerName = "reader-notification-producer";

    public Task PublishAsync(UserNotificationEvent notification, CancellationToken cancellationToken = default) =>
        producerAccessor.GetProducer(ProducerName)
            .ProduceAsync(notification.EventId, JsonSerializer.SerializeToUtf8Bytes(notification));
}
