using Contracts.Events;

namespace Auth.Domain.Interfaces;

public interface IMailEventPublisher
{
    Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default);
}
