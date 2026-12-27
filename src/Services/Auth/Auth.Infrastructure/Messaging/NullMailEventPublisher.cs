using Auth.Domain.Interfaces;
using Contracts.Events;

namespace Auth.Infrastructure.Messaging;

public sealed class NullMailEventPublisher : IMailEventPublisher
{
    public Task PublishAsync(MailEvent mailEvent, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
