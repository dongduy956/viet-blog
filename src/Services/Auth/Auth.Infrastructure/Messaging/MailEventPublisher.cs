using System.Text.Json;
using Auth.Domain.Interfaces;
using Contracts.Events;
using KafkaFlow;
using KafkaFlow.Producers;

namespace Auth.Infrastructure.Messaging;

public sealed class MailEventPublisher(IProducerAccessor producerAccessor) : IMailEventPublisher
{
    public const string ProducerName = "mail-event-producer";
    public const string TopicName = MailEventTopics.Mail;

    public Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(mailEvent);
        return producerAccessor.GetProducer(ProducerName)
            .ProduceAsync(mailEvent.RecipientEmail, payload);
    }
}
