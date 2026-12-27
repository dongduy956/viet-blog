using Jobs.Application.Broadcasts;
using Jobs.Domain.Entities;
using Jobs.Infrastructure.Persistence;
using Jobs.Infrastructure.Sinks;
using Jobs.Infrastructure.Sinks.Avro;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("job_api")]
public sealed class BroadcastJobSearchMappingTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task result_json_maps_succeeded_and_failed_counts()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<BroadcastJobSearchService>();
        var job = CreateJob(BroadcastJobSerializer.SerializeResult(
            new BroadcastJobResult(5, 3, 2, [])));
        db.Jobs.Add(job);
        await db.SaveChangesAsync();

        var aggregate = await ReadAggregateAsync(service, job.Id);

        Assert.Equal(3, aggregate.Succeeded);
        Assert.Equal(2, aggregate.Failed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task missing_or_invalid_result_json_shape_maps_zero_counts(string? resultJson)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<BroadcastJobSearchService>();
        var job = CreateJob(resultJson);
        db.Jobs.Add(job);
        await db.SaveChangesAsync();

        var aggregate = await ReadAggregateAsync(service, job.Id);

        Assert.Equal(0, aggregate.Succeeded);
        Assert.Equal(0, aggregate.Failed);
    }

    private static JobEntity CreateJob(string? resultJson)
    {
        var now = DateTime.UtcNow;
        return new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 42,
            RequestJson = BroadcastJobSerializer.Serialize(new CreateBroadcastJob(
                BroadcastChannel.Email,
                "Mapping test",
                "Hello",
                [new BroadcastJobRecipient(1, "reader@example.com", "Reader")],
                now)),
            ResultJson = resultJson,
            Status = JobStatus.Completed,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private static async Task<BroadcastJob> ReadAggregateAsync(
        BroadcastJobSearchService service,
        long jobId)
    {
        var aggregate = Assert.Single(await service.GetAggregateDataAsync(
            new BroadcastJobCdcEvent
            {
                Id = jobId,
                ActionType = BroadcastJobActionType.Update
            }));

        return Assert.IsType<BroadcastJob>(aggregate.Value);
    }
}
