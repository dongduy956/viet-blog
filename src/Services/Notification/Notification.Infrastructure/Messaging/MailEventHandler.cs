using KafkaFlow;

namespace Notification.Infrastructure.Messaging;

public sealed class MailEventHandler(ISmtpMailSender mailSender) : IMessageHandler<byte[]>
{
    public Task Handle(IMessageContext context, byte[] message) => mailSender.SendAsync(message);
}
