using Avro.Generic;
using Auth.Infrastructure.Sinks.Avro;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Confluent.Kafka;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Auth.Infrastructure.Sinks;

public sealed class UserKafka : DbToKafkaSinkClient<EntityKey, UserSearch>
{
    private const int BatchSize = 50;
    private const string UserTopic = "auth.Users";
    private readonly string[] cdcTopics;
    private readonly IUserSearchService userSearchService;

    public UserKafka(
        IConfiguration configuration,
        IOptions<KafkaOption> options,
        IUserSearchService userSearchService) : base(options)
    {
        this.userSearchService = userSearchService;
        cdcTopics = configuration.GetSection("Kafka:UserCdcTopics").Get<string[]>() ?? [];
    }

    protected override string TopicName => UserTopic;

    public override IEnumerable<string> GetCdcTopics() => cdcTopics;

    protected override async Task Impl_DataChangedAsync(
        string jobName,
        IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
        CancellationToken cancellationToken)
    {
        var events = ExtractRecords(cdcItems).ToArray();
        var aggregateData = await userSearchService.GetAggregateDataAsync(events);
        await Task.WhenAll(aggregateData.Select(item => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, UserSearch> { Key = item.Key, Value = item.Value! },
            cancellationToken)));
    }

    protected override async Task<(string? LastId, bool Eof)> Impl_InitDataAsync(
        string jobName,
        string? lastId,
        CancellationToken cancellationToken)
    {
        var aggregateData = (await userSearchService.GetAggregateDataAsync(
            string.IsNullOrEmpty(lastId) ? null : long.Parse(lastId),
            BatchSize)).ToArray();
        if (aggregateData.Length == 0)
            return (lastId, true);

        await Task.WhenAll(aggregateData.Select(item => Producer.ProduceAsync(
            TopicName,
            new Message<EntityKey, UserSearch> { Key = item.Key, Value = item.Value! },
            cancellationToken)));
        var nextLastId = aggregateData.MinBy(item => item.Key.Id).Key.Id;
        return (nextLastId.ToString(), aggregateData.Length < BatchSize);
    }

    internal static IEnumerable<UserCdcEvent> ExtractRecords(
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

            if (item.Topic.EndsWith(".users", StringComparison.OrdinalIgnoreCase))
            {
                yield return new UserCdcEvent
                {
                    UserId = Convert.ToInt64(record["id"]),
                    IsDeleted = after is null || after["deleted_at"] is not null,
                    ActionType = before is null ? UserActionType.Create : UserActionType.Update
                };
                continue;
            }

            if (item.Topic.EndsWith(".user_roles", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var userId in new[] { before, after }
                             .Where(value => value is not null)
                             .Select(value => Convert.ToInt64(value!["user_id"]))
                             .Distinct())
                    yield return new UserCdcEvent { UserId = userId, ActionType = UserActionType.Update };
                continue;
            }

            if (item.Topic.EndsWith(".user_follows", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var userId in new[] { before, after }.Where(value => value is not null)
                             .Select(value => Convert.ToInt64(value!["following_id"])).Distinct())
                    yield return new UserCdcEvent { UserId = userId };
                continue;
            }

            if (item.Topic.EndsWith(".roles", StringComparison.OrdinalIgnoreCase))
                yield return new UserCdcEvent
                {
                    RoleId = Convert.ToInt64(record["id"]),
                    ActionType = UserActionType.Update
                };
        }
    }
}
