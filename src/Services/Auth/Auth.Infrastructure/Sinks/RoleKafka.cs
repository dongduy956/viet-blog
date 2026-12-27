using Avro.Generic;
using Auth.Infrastructure.Sinks.Avro;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Auth.Infrastructure.Sinks;

public sealed class RoleKafka : DbToKafkaSinkClient<EntityKey, Role>
{
    private const int BatchSize = 50;
    private const string RoleTopic = "auth.Roles";
    private readonly string[] cdcTopics;
    private readonly IRoleSearchService roleService;

    public RoleKafka(
        IConfiguration configuration,
        IOptions<KafkaOption> options,
        IRoleSearchService roleService) : base(options)
    {
        this.roleService = roleService;
        cdcTopics = configuration.GetSection("Kafka:CdcTopics").Get<string[]>() ?? [];
    }

    protected override string TopicName => RoleTopic;

    protected override async Task Impl_DataChangedAsync(
        string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
        CancellationToken cancellationToken)
    {
        var roleRecords = ExtractRecords(cdcItems).ToArray();
        var aggregateData = await roleService.GetAggregateDataAsync(roleRecords);
        var tasks = aggregateData.Select(role => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, Role>
            {
                Key = role.Key,
                Value = role.Value!
            },
            cancellationToken));
        await Task.WhenAll(tasks);
    }

    public override IEnumerable<string> GetCdcTopics() => cdcTopics;

    protected override async Task<(string? LastId, bool Eof)> Impl_InitDataAsync(
        string jobName,
        string? lastId,
        CancellationToken cancellationToken)
    {
        var aggregateData = (await roleService.GetAggregateDataAsync(
            string.IsNullOrEmpty(lastId) ? null : long.Parse(lastId),
            BatchSize)).ToArray();
        foreach (var role in aggregateData.Where(item => item.Value is not null))
            role.Value!.ActionType = ActionType.Init;

        if (aggregateData.Length == 0)
            return (lastId, true);

        var tasks = aggregateData.Select(role => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, Role>
            {
                Key = role.Key,
                Value = role.Value!
            },
            cancellationToken));
        await Task.WhenAll(tasks);

        var nextLastId = aggregateData.MinBy(role => role.Key.Id).Key.Id;
        return (nextLastId.ToString(), aggregateData.Length < BatchSize);
    }

    internal static IEnumerable<RoleCdcEvent> ExtractRecords(
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> data)
    {
        foreach (var item in data)
        {
            if (item.Message.Value is null)
                continue;

            var before = item.Message.Value["before"] as GenericRecord;
            var after = item.Message.Value["after"] as GenericRecord;
            var record = after ?? before;
            if (record is null)
                continue;

            var updates = new List<Updates>();
            if (before is not null && after is not null)
            {
                AddUpdate(updates, "Code", before["code"], after["code"]);
                AddUpdate(updates, "Name", before["name"], after["name"]);
                AddUpdate(updates, "Description", before["description"], after["description"]);
                AddUpdate(updates, "IsSystem", before["is_system"], after["is_system"]);
                AddUpdate(updates, "IsActive", before["is_active"], after["is_active"]);
                AddUpdate(updates, "GrantAllPermissions", before["grant_all_permissions"], after["grant_all_permissions"]);
            }

            yield return new RoleCdcEvent
            {
                Id = Convert.ToInt64(record["id"]),
                IsDeleted = after is null || after["deleted_at"] is not null,
                Updates = updates,
                ActionType = before is null ? ActionType.Create : ActionType.Update
            };
        }
    }

    private static void AddUpdate(
        ICollection<Updates> updates,
        string field,
        object? before,
        object? after)
    {
        var beforeValue = Convert.ToString(before, System.Globalization.CultureInfo.InvariantCulture);
        var afterValue = Convert.ToString(after, System.Globalization.CultureInfo.InvariantCulture);
        if (beforeValue == afterValue)
            return;

        updates.Add(new Updates
        {
            Field = field,
            Before = beforeValue,
            After = afterValue
        });
    }
}
