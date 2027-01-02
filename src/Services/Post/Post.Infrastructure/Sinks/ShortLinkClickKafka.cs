using Avro.Generic;
using Confluent.Kafka;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Post.Domain.Entities;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks.Avro;

namespace Post.Infrastructure.Sinks;

// Publish absolute counters. Reading current rows also makes retries and repeated CDC events idempotent.
public sealed class ShortLinkClickKafka(IConfiguration configuration, IOptions<KafkaOption> options, PostDbContext db)
    : DbToKafkaSinkClient<EntityKey, ShortLinkClick>(options)
{
    private const int BatchSize = 500;
    protected override string TopicName => "post.ShortLinkClicks";
    public override IEnumerable<string> GetCdcTopics() =>
        configuration.GetSection("Kafka:ShortLinkClickCdcTopics").Get<string[]>() ?? [];

    protected override async Task Impl_DataChangedAsync(string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems, CancellationToken cancellationToken)
    {
        var ids = cdcItems.Select(item => item.Message.Value)
            .Where(value => value != null)
            .Select(value => (value["after"] ?? value["before"]) as GenericRecord)
            .OfType<GenericRecord>().Select(row => Convert.ToInt64(row["id"])).Distinct().ToArray();
        if (ids.Length == 0) return;
        var rows = await db.ShortLinkClicks.AsNoTracking().Where(row => ids.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        await Task.WhenAll(ids.Select(id => SendAsync(id, rows.GetValueOrDefault(id), cancellationToken)));
    }

    protected override async Task<(string? LastId, bool Eof)> Impl_InitDataAsync(
        string jobName, string? lastId, CancellationToken cancellationToken)
    {
        var query = db.ShortLinkClicks.AsNoTracking();
        if (!string.IsNullOrEmpty(lastId))
        {
            var upper = long.Parse(lastId);
            query = query.Where(row => row.Id < upper);
        }
        var rows = await query.OrderByDescending(row => row.Id).Take(BatchSize).ToListAsync(cancellationToken);
        await Task.WhenAll(rows.Select(row => SendAsync(row.Id, row, cancellationToken)));
        return (rows.LastOrDefault()?.Id.ToString() ?? lastId, rows.Count < BatchSize);
    }

    public static ShortLinkClick Project(ShortLinkClickEntity row) => new()
    {
        Id = row.Id, LinkId = row.LinkId, Source = row.Source, Device = row.Device, Clicks = row.Clicks,
        DayStartUtc = row.Day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7).Ticks
    };

    private Task SendAsync(long id, ShortLinkClickEntity? row, CancellationToken token) =>
        Producer.ProduceAsync(TopicName, new Message<EntityKey, ShortLinkClick>
        {
            Key = new EntityKey { Id = id }, Value = row == null ? null! : Project(row)
        }, token);
}
