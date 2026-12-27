using Auth.Infrastructure.Sinks.Avro;
using Elasticsearch;
using Kafka.Sink.Serialization.Avro;

namespace Auth.Infrastructure.Sinks;

public interface IUserSearchService
{
    Task EnsureCreatedAsync(CancellationToken cancellationToken = default);
    Task EnsureDeletedAsync(CancellationToken cancellationToken = default);
    Task RefreshAsync(CancellationToken cancellationToken = default);
    Task<ElasticsearchSearchResult> SearchAsync(object body, object? routing = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<(EntityKey Key, UserSearch? Value)>> GetAggregateDataAsync(long? sinceId, int size);
    Task<IEnumerable<(EntityKey Key, UserSearch? Value)>> GetAggregateDataAsync(params UserCdcEvent[] events);
    Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, UserSearch? Value)> data);
}

public sealed class UserCdcEvent
{
    public long UserId { get; init; }
    public long? RoleId { get; init; }
    public bool IsDeleted { get; init; }
    public UserActionType ActionType { get; init; } = UserActionType.Update;
}
