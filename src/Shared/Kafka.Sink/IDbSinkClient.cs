using Avro.Generic;
using Confluent.Kafka;

namespace Kafka.Sink;

public interface IDbSinkClient : IDisposable
{
    Task<(string? LastId, bool Eof)> InitDataAsync(
        string jobName,
        string? lastId,
        CancellationToken cancellationToken);

    IEnumerable<string> GetCdcTopics();

    Task DataChangedAsync(
        string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
        CancellationToken cancellationToken);
}
