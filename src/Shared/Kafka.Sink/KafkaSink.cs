using Confluent.Kafka;
using Confluent.Kafka.SyncOverAsync;
using Confluent.SchemaRegistry.Serdes;

namespace Kafka.Sink;

public abstract class KafkaSink<TKey, TValue>
{
    private const int DefaultBatchSize = 300;
    private static readonly TimeSpan DefaultBatchWindow = TimeSpan.FromMilliseconds(300);
    private readonly string consumerGroupId;
    private readonly KafkaOption kafkaOptions;
    private readonly AutoOffsetReset autoOffsetReset;
    private readonly KafkaSinkDeserializerType valueDeserializerType;
    private readonly KafkaSinkDeserializerType keyDeserializerType;
    private readonly int batchSize;

    protected KafkaSink(
        string jobName,
        KafkaOption kafkaOptions,
        KafkaSinkDeserializerType valueDeserializerType = KafkaSinkDeserializerType.Avro,
        KafkaSinkDeserializerType keyDeserializerType = KafkaSinkDeserializerType.Avro,
        AutoOffsetReset autoOffsetReset = AutoOffsetReset.Earliest,
        int batchSize = DefaultBatchSize)
    {
        if (batchSize <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(batchSize),
                batchSize,
                "Batch size must be greater than zero.");

        consumerGroupId = jobName;
        this.kafkaOptions = kafkaOptions;
        this.valueDeserializerType = valueDeserializerType;
        this.keyDeserializerType = keyDeserializerType;
        this.autoOffsetReset = autoOffsetReset;
        this.batchSize = batchSize;
    }

    public async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        foreach (var consumeResults in Poll(stoppingToken))
        {
            if (consumeResults.Any())
                await ConsumeAsync(consumeResults, stoppingToken);
        }
    }

    protected abstract Task ConsumeAsync(
        IEnumerable<ConsumeResult<TKey, TValue>> consumeResults,
        CancellationToken cancellationToken);

    protected abstract IEnumerable<string> TopicNames { get; }

    internal int BatchSize => batchSize;

    private IEnumerable<IEnumerable<ConsumeResult<TKey, TValue>>> Poll(
        CancellationToken cancellationToken)
    {
        using var consumer = CreateConsumer();
        consumer.Subscribe(TopicNames);

        foreach (var consumeResults in consumer.ToBatchEnumerable(
                     DefaultBatchWindow,
                     batchSize,
                     cancellationToken))
        {
            yield return consumeResults;

            if (consumeResults.Any())
                consumer.Commit(consumeResults.Select(result => result.TopicPartitionOffset));
        }
    }

    private IConsumer<TKey, TValue> CreateConsumer()
    {
        var consumerConfig = kafkaOptions.CreateConsumerConfig();
        consumerConfig.GroupId = consumerGroupId;
        consumerConfig.AutoOffsetReset = autoOffsetReset;
        consumerConfig.EnablePartitionEof = true;
        var builder = new ConsumerBuilder<TKey, TValue>(consumerConfig);

        if (valueDeserializerType != KafkaSinkDeserializerType.Native)
            builder.SetValueDeserializer(CreateDeserializer<TValue>(valueDeserializerType));
        if (keyDeserializerType != KafkaSinkDeserializerType.Native)
            builder.SetKeyDeserializer(CreateDeserializer<TKey>(keyDeserializerType));

        return builder.Build();
    }

    private IDeserializer<T>? CreateDeserializer<T>(KafkaSinkDeserializerType deserializerType) =>
        deserializerType switch
        {
            KafkaSinkDeserializerType.Avro => new AvroDeserializer<T>(
                kafkaOptions.CachedSchemaRegistryClient!).AsSyncOverAsync(),
            KafkaSinkDeserializerType.Json => new KafkaJsonDeserializer<T>(),
            _ => null
        };
}
