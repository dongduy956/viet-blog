using Elasticsearch;
using Jobs.Application.Broadcasts;
using Jobs.Domain.Entities;
using Jobs.Infrastructure.Persistence;
using Jobs.Infrastructure.Sinks;
using Jobs.Infrastructure.Sinks.Avro;
using Kafka.Sink.Serialization.Avro;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("job_api")]
public sealed class BroadcastJobSearchSinkTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task aggregate_contains_broadcast_metadata_and_updates()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<BroadcastJobSearchService>();
        var job = CreateBroadcastJob();
        db.Jobs.Add(job);
        await db.SaveChangesAsync();

        var aggregate = Assert.Single(await service.GetAggregateDataAsync(
            new BroadcastJobCdcEvent
            {
                Id = job.Id,
                ActionType = BroadcastJobActionType.Update,
                Updates =
                [
                    new BroadcastJobUpdate
                    {
                        Field = "Status",
                        Before = "Pending",
                        After = "Processing"
                    }
                ]
            }));

        Assert.Equal(job.Id, aggregate.Key.Id);
        Assert.NotNull(aggregate.Value);
        Assert.Equal("email", aggregate.Value.Channel);
        Assert.Equal("Search sink", aggregate.Value.Subject);
        Assert.Equal(1, aggregate.Value.RecipientCount);
        Assert.Equal(3, aggregate.Value.Succeeded);
        Assert.Equal(2, aggregate.Value.Failed);
        Assert.Equal("pending", aggregate.Value.Status);
        Assert.Equal("Status", Assert.Single(aggregate.Value.Updates).Field);
    }

    [Fact]
    public async Task index_to_els_indexes_broadcasts_and_deletes_documents()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<BroadcastJobSearchService>();
        var indexedId = Random.Shared.NextInt64(1_000_000_000, long.MaxValue);
        var deletedId = indexedId - 1;

        var count = await service.IndexToElsAsync(
        [
            IndexedBroadcast(indexedId),
            (new EntityKey { Id = deletedId }, null)
        ]);
        await service.RefreshAsync();
        var result = await service.SearchAsync(new
        {
            query = ElasticsearchQuery.Ids([indexedId, deletedId])
        });

        Assert.Equal(2, count);
        Assert.Equal([indexedId], result.Ids);
    }

    private static JobEntity CreateBroadcastJob()
    {
        var now = DateTime.UtcNow;
        return new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 42,
            RequestJson = BroadcastJobSerializer.Serialize(new CreateBroadcastJob(
                BroadcastChannel.Email,
                "Search sink",
                "Hello",
                [new BroadcastJobRecipient(1, "reader@example.com", "Reader")],
                now)),
            ResultJson = BroadcastJobSerializer.SerializeResult(
                new BroadcastJobResult(5, 3, 2, [])),
            Status = JobStatus.Pending,
            ScheduledAt = now.AddHours(1),
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private static (EntityKey Key, BroadcastJob Value) IndexedBroadcast(long id) =>
        (new EntityKey { Id = id }, new BroadcastJob
        {
            Id = id,
            RequestedBy = 42,
            Status = "pending",
            Progress = 0,
            Attempts = 0,
            IsScheduled = true,
            ScheduledAt = DateTime.UtcNow.AddHours(1).Ticks,
            CreatedAt = DateTime.UtcNow.Ticks,
            UpdatedAt = DateTime.UtcNow.Ticks,
            StartedAt = null,
            CompletedAt = null,
            Channel = "email",
            Subject = "Search sink",
            RecipientCount = 1,
            Succeeded = 3,
            Failed = 2,
            Updates = [],
            ActionType = BroadcastJobActionType.Update
        });
}
