using System.Diagnostics;
using Confluent.Kafka;

namespace Kafka.Sink;

internal static class KafkaHelpers
{
    public static void ConsumerSeekToTime(
        KafkaOption kafkaOptions,
        string groupId,
        string[] topics,
        DateTimeOffset dateTime)
    {
        var consumerConfig = kafkaOptions.CreateConsumerConfig();
        consumerConfig.GroupId = groupId;
        var topicPartitionTimestamps = GetTopicPartitions(kafkaOptions, topics)
            .Select(topicPartition => new TopicPartitionTimestamp(
                topicPartition,
                new Timestamp(dateTime)));
        using var consumer = new ConsumerBuilder<byte[], byte[]>(consumerConfig).Build();
        var partitionOffsets = consumer.OffsetsForTimes(
            topicPartitionTimestamps,
            TimeSpan.FromSeconds(20));
        consumer.Assign(partitionOffsets);
        var offsetsToCommit = partitionOffsets.Where(item => !item.Offset.IsSpecial).ToArray();

        if (offsetsToCommit.Any())
            consumer.Commit(offsetsToCommit);

        consumer.Close();
    }

    internal static IEnumerable<IEnumerable<ConsumeResult<TKey, TValue>>> ToBatchEnumerable<TKey, TValue>(
        this IConsumer<TKey, TValue> consumer,
        TimeSpan pollTime,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var batch = new List<ConsumeResult<TKey, TValue>>();
        var batchTimer = Stopwatch.StartNew();

        foreach (var consumeResult in consumer.ToEnumerableInternal(pollTime, cancellationToken))
        {
            if (consumeResult is { IsPartitionEOF: false })
                batch.Add(consumeResult);

            if (batch.Count == batchSize || batchTimer.Elapsed >= pollTime)
            {
                yield return batch;
                batchTimer.Restart();
                batch = [];
            }
        }
    }

    internal static IEnumerable<ConsumeResult<TKey, TValue>> ToEnumerable<TKey, TValue>(
        this IConsumer<TKey, TValue> consumer,
        TimeSpan pollTime,
        CancellationToken cancellationToken)
    {
        foreach (var consumeResult in consumer.ToEnumerableInternal(pollTime, cancellationToken))
        {
            if (consumeResult is { IsPartitionEOF: false })
                yield return consumeResult;
        }
    }

    private static IEnumerable<ConsumeResult<TKey, TValue>> ToEnumerableInternal<TKey, TValue>(
        this IConsumer<TKey, TValue> consumer,
        TimeSpan pollTime,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var consumeResult = consumer.Consume(pollTime);
            if (cancellationToken.IsCancellationRequested)
                break;
            yield return consumeResult;
        }
    }

    private static IEnumerable<TopicPartition> GetTopicPartitions(
        KafkaOption kafkaOptions,
        string[] topics)
    {
        using var adminClient = new AdminClientBuilder(kafkaOptions.CreateAdminClientConfig()).Build();
        foreach (var topic in topics)
        {
            var metadata = adminClient.GetMetadata(topic, TimeSpan.FromSeconds(20));
            foreach (var topicMetadata in metadata.Topics)
            foreach (var partitionMetadata in topicMetadata.Partitions)
                yield return new TopicPartition(
                    topicMetadata.Topic,
                    new Partition(partitionMetadata.PartitionId));
        }
    }
}
