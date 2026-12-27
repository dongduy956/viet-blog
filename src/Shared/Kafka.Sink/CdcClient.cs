using Avro.Generic;
using Confluent.Kafka;
using Confluent.Kafka.SyncOverAsync;
using Confluent.SchemaRegistry.Serdes;

namespace Kafka.Sink;

internal sealed class CdcClient(
    string jobName,
    string[] topics,
    KafkaOption kafkaOptions)
{
    public IEnumerable<IEnumerable<ConsumeResult<GenericRecord, GenericRecord>>> CdcPoll(
        CancellationToken cancellationToken)
    {
        using var consumer = CreateConsumer();
        consumer.Subscribe(topics);

        foreach (var consumeResults in consumer.ToBatchEnumerable(
                     TimeSpan.FromMilliseconds(300),
                     300,
                     cancellationToken))
        {
            yield return consumeResults;

            if (consumeResults.Any())
                consumer.Commit(consumeResults.Select(result => result.TopicPartitionOffset));
        }
    }

    private IConsumer<GenericRecord, GenericRecord> CreateConsumer()
    {
        var consumerConfig = kafkaOptions.CreateConsumerConfig();
        consumerConfig.GroupId = jobName;
        consumerConfig.AutoOffsetReset = AutoOffsetReset.Latest;
        consumerConfig.EnablePartitionEof = true;
        return new ConsumerBuilder<GenericRecord, GenericRecord>(consumerConfig)
            .SetValueDeserializer(
                new AvroDeserializer<GenericRecord>(
                    kafkaOptions.CachedSchemaRegistryClient!).AsSyncOverAsync())
            .SetKeyDeserializer(
                new AvroDeserializer<GenericRecord>(
                    kafkaOptions.CachedSchemaRegistryClient!).AsSyncOverAsync())
            .Build();
    }
}
