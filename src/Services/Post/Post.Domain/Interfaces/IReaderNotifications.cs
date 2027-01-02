using Contracts.Events;

namespace Post.Domain.Interfaces;

public interface IReaderNotificationPublisher
{
    Task PublishAsync(UserNotificationEvent notification, CancellationToken cancellationToken = default);
}

public interface IFollowerDirectory
{
    IAsyncEnumerable<IReadOnlyList<long>> GetFollowerIdsAsync(long authorId, CancellationToken cancellationToken = default);
}
