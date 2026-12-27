using Jobs.Domain.Entities;

namespace Jobs.Domain.Interfaces;

public interface IBroadcastChannelPublisher
{
    BroadcastChannel Channel { get; }

    Task PublishAsync(
        BroadcastMessage message,
        CancellationToken cancellationToken = default);
}

public sealed record BroadcastMessage(
    string Address,
    string? DisplayName,
    string Subject,
    string Content,
    long BroadcastId,
    int Position);
