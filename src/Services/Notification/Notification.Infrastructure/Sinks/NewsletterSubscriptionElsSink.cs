using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Notification.Infrastructure.Sinks.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

namespace Notification.Infrastructure.Sinks;

public sealed class NewsletterSubscriptionElsSink(
    IOptions<KafkaOption> options,
    INewsletterSubscriptionSearchService searchService)
    : KafkaSink<EntityKey, NewsletterSubscription>(
        nameof(NewsletterSubscriptionElsSink),
        options.Value,
        batchSize: 600)
{
    protected override IEnumerable<string> TopicNames =>
        ["notification.NewsletterSubscriptions"];

    protected override async Task ConsumeAsync(
        IEnumerable<ConsumeResult<EntityKey, NewsletterSubscription>> data,
        CancellationToken cancellationToken)
    {
        await searchService.IndexToElsAsync(data.Select(item =>
            (item.Message.Key, (NewsletterSubscription?)item.Message.Value)));
    }
}
