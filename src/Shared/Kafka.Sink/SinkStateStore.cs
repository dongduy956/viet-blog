using Kafka.Sink.Serialization.Avro;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Confluent.Kafka.SyncOverAsync;
using Confluent.SchemaRegistry.Serdes;

namespace Kafka.Sink;

internal class SinkStateStore(string jobName, KafkaOption kafkaOptions) : IDisposable
{
    private readonly string stateTopicName = kafkaOptions.SinkStateTopic;
    private readonly IProducer<string, SinkInitializeState> stateProducer = new ProducerBuilder<string, SinkInitializeState>(
                kafkaOptions.CreateProducerConfig())
            .SetValueSerializer(
                new AvroSerializer<SinkInitializeState>(kafkaOptions.CachedSchemaRegistryClient!))
            .Build();
    private readonly SemaphoreSlim topicCreationLock = new(1, 1);
    private bool topicReady;

    public async Task SetInitializeStateAsync(SinkInitializeState state)
    {
        await EnsureTopicsCreatedAsync();
        var topicPartition = new TopicPartition(stateTopicName, new Partition(0));
        await stateProducer.ProduceAsync(
            topicPartition,
            new Message<string, SinkInitializeState> { Key = jobName, Value = state });
    }

    public async Task<SinkInitializeState?> GetInitializeState(CancellationToken cancellationToken)
    {
        await EnsureTopicsCreatedAsync();
        return ReadToEnd(stateTopicName, jobName, cancellationToken).LastOrDefault();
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
            var topicSpecification = new TopicSpecification
            {
                Name = stateTopicName,
                ReplicationFactor = 1,
                NumPartitions = 1,
                Configs = new Dictionary<string, string> { { "cleanup.policy", "compact" } }
            };
            await adminClient.CreateTopicsAsync([topicSpecification]);
            topicReady = true;
        }
        catch (CreateTopicsException)
        {
            topicReady = true;
        }
        finally
        {
            topicCreationLock.Release();
        }
    }

    private IEnumerable<SinkInitializeState> ReadToEnd(
        string topic,
        string key,
        CancellationToken cancellationToken)
    {
        var consumerConfig = kafkaOptions.CreateConsumerConfig();
        consumerConfig.EnablePartitionEof = true;
        consumerConfig.AutoOffsetReset = AutoOffsetReset.Earliest;
        consumerConfig.GroupId = $"{nameof(SinkStateStore)}-{jobName}";

        var consumerBuilder = new ConsumerBuilder<string, SinkInitializeState>(consumerConfig)
            .SetValueDeserializer(
                new AvroDeserializer<SinkInitializeState>(
                    kafkaOptions.CachedSchemaRegistryClient!).AsSyncOverAsync());
        using var consumer = consumerBuilder.Build();
        consumer.Assign(new TopicPartition(topic, new Partition(0)));

        while (!cancellationToken.IsCancellationRequested)
        {
            ConsumeResult<string, SinkInitializeState> consumeResult;
            try
            {
                consumeResult = consumer.Consume(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                consumer.Close();
                break;
            }

            if (consumeResult.IsPartitionEOF)
                break;
            if (consumeResult.Message.Key == key)
                yield return consumeResult.Message.Value;
        }
    }

    public void Dispose()
    {
        stateProducer.Dispose();
        topicCreationLock.Dispose();
        GC.SuppressFinalize(this);
    }
}
