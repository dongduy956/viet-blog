using Elasticsearch;
using Kafka.Sink.Serialization.Avro;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

public interface IPostSearchService
{
    Task EnsureCreatedAsync(CancellationToken cancellationToken = default);
    Task EnsureDeletedAsync(CancellationToken cancellationToken = default);
    Task RefreshAsync(CancellationToken cancellationToken = default);
    Task<ElasticsearchSearchResult> SearchAsync(object body, object? routing = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<(EntityKey Key, PostSearch? Value)>> GetAggregateDataAsync(long? sinceId, int size);
    Task<IEnumerable<(EntityKey Key, PostSearch? Value)>> GetAggregateDataAsync(params PostCdcEvent[] events);
    Task<int> IndexToElsAsync(IEnumerable<(EntityKey Key, PostSearch? Value)> data);
}
