using Contracts.Events;

namespace Notification.Domain.Interfaces;

public interface INotificationMailPublisher
{
    Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default);
}
