using Avro.Generic;
using Avro.Specific;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Confluent.SchemaRegistry.Serdes;
using Microsoft.Extensions.Options;

namespace Kafka.Sink;

public abstract class DbToKafkaSinkClient<TKey, TValue> : IDbSinkClient
    where TValue : ISpecificRecord
{
    private readonly SemaphoreSlim topicCreationLock = new(1, 1);
    private readonly SemaphoreSlim operationLock = new(1, 1);
    private readonly KafkaOption kafkaOptions;
    private bool topicReady;

    protected readonly IProducer<TKey, TValue> Producer;

    protected DbToKafkaSinkClient(IOptions<KafkaOption> options)
    {
        kafkaOptions = options.Value;
        Producer = new ProducerBuilder<TKey, TValue>(kafkaOptions.CreateProducerConfig())
            .SetKeySerializer(new AvroSerializer<TKey>(kafkaOptions.CachedSchemaRegistryClient!))
            .SetValueSerializer(new AvroSerializer<TValue>(kafkaOptions.CachedSchemaRegistryClient!))
            .Build();
    }

    public async Task DataChangedAsync(
        string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
        CancellationToken cancellationToken)
    {
        try
        {
            await operationLock.WaitAsync();
            await EnsureTopicsCreatedAsync();
            await Impl_DataChangedAsync(jobName, cdcItems, cancellationToken);
        }
        finally
        {
            operationLock.Release();
        }
    }

    protected abstract Task Impl_DataChangedAsync(
        string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
        CancellationToken cancellationToken);

    protected abstract Task<(string? LastId, bool Eof)> Impl_InitDataAsync(
        string jobName,
        string? lastId,
        CancellationToken cancellationToken);

    public abstract IEnumerable<string> GetCdcTopics();
    protected abstract string TopicName { get; }

    // canonical topic contract explicitly requires three partitions.
    protected virtual int? TopicPartitions => null;

    public async Task<(string? LastId, bool Eof)> InitDataAsync(
        string jobName,
        string? lastId,
        CancellationToken cancellationToken)
    {
        try
        {
            await operationLock.WaitAsync();
            await EnsureTopicsCreatedAsync();
            return await Impl_InitDataAsync(jobName, lastId, cancellationToken);
        }
        finally
        {
            operationLock.Release();
        }
    }

    private async Task EnsureTopicsCreatedAsync()
    {
        if (topicReady)
            return;

        await topicCreationLock.WaitAsync();
        try
        {
            if (topicReady)
                return;

            using var adminClient = new AdminClientBuilder(kafkaOptions.CreateAdminClientConfig()).Build();
            var topicSpecification = CreateTopicSpecification();
            await adminClient.CreateTopicsAsync([topicSpecification]);
            topicReady = true;
        }
        catch (CreateTopicsException exception)
        {
            if (exception.Results
                .Select(result => result.Error.Code)
                .Any(code => code != ErrorCode.TopicAlreadyExists && code != ErrorCode.NoError))
                throw new Exception("Unable to create topics", exception);

            topicReady = true;
        }
        finally
        {
            topicCreationLock.Release();
        }
    }

    private TopicSpecification CreateTopicSpecification()
    {
        var topicSpecification = new TopicSpecification
        {
            Name = TopicName,
            Configs = new Dictionary<string, string> { { "cleanup.policy", "compact" } }
        };
        if (TopicPartitions.HasValue)
            topicSpecification.NumPartitions = TopicPartitions.Value;

        return topicSpecification;
    }

    public void Dispose()
    {
        Producer.Dispose();
        operationLock.Dispose();
        topicCreationLock.Dispose();
        GC.SuppressFinalize(this);
    }
}
