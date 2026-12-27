using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Jobs.Infrastructure.Persistence;
using Jobs.Application.Imports;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

[Collection("job_api")]
public sealed class JobQueueTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => host.StopWorkerAsync();

    [Fact]
    public async Task Only_one_worker_claims_a_pending_job()
    {
        var pending = await AddAsync();
        var claims = await Task.WhenAll(
            Task.Run(() => UseQueueAsync(queue => queue.TryClaimAsync(pending.Id, pending.JobType, default))),
            Task.Run(() => UseQueueAsync(queue => queue.TryClaimAsync(pending.Id, pending.JobType, default))));
        var claimed = Assert.Single(claims, job => job != null)!;
        Assert.Equal(pending.Id, claimed.Id);
        Assert.Equal(JobStatus.Processing, claimed.Status);
        Assert.Equal(1, claimed.Attempts);
        Assert.NotNull(claimed.LeaseId);
    }

    [Fact]
    public async Task Scheduled_job_is_not_claimed_before_its_due_time()
    {
        var scheduled = await AddAsync(new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 42,
            ScheduledAt = DateTime.UtcNow.AddHours(1)
        });

        Assert.Null(await UseQueueAsync(queue => queue.TryClaimAsync(scheduled.Id, scheduled.JobType, default)));

        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
            await db.Jobs.Where(job => job.Id == scheduled.Id)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(job => job.ScheduledAt, DateTime.UtcNow.AddSeconds(-1)));
        }

        var claimed = await UseQueueAsync(queue => queue.TryClaimAsync(scheduled.Id, scheduled.JobType, default));
        Assert.NotNull(claimed);
        Assert.Equal(scheduled.Id, claimed.Id);
    }

    [Fact]
    public async Task Reclaims_expired_lease_and_rejects_stale_worker_completion()
    {
        var stale = await AddAsync(new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = 42,
            Status = JobStatus.Processing,
            Attempts = 1,
            LeaseId = Guid.NewGuid(),
            LeaseExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            Progress = 99
        });
        var claimed = (await UseQueueAsync(queue => queue.TryClaimAsync(stale.Id, stale.JobType, default)))!;
        Assert.Equal(2, claimed.Attempts);
        Assert.Equal(0, claimed.Progress);
        Assert.NotEqual(stale.LeaseId, claimed.LeaseId);
        Assert.False(await UseQueueAsync(queue => queue.CompleteAsync(stale, 100, "{}", default)));
        Assert.True(await UseQueueAsync(queue => queue.RenewAsync(claimed, 50, default)));
        Assert.Equal(50, (await GetAsync(claimed.Id)).Progress);
        Assert.True(await UseQueueAsync(queue => queue.CompleteAsync(claimed, 60, "{}", default)));
        Assert.Equal(JobStatus.Completed, (await GetAsync(claimed.Id)).Status);
        Assert.Null(await UseQueueAsync(queue => queue.TryClaimAsync(claimed.Id, claimed.JobType, default)));
    }

    [Fact]
    public async Task Reclaimed_broadcast_preserves_its_delivery_checkpoint()
    {
        const string checkpoint = "{\"total\":2,\"succeeded\":1,\"failed\":0,\"failures\":[]}";
        var stale = await AddAsync(new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 42,
            Status = JobStatus.Processing,
            Attempts = 1,
            LeaseId = Guid.NewGuid(),
            LeaseExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            Progress = 1,
            ResultJson = checkpoint
        });

        var claimed = (await UseQueueAsync(queue => queue.TryClaimAsync(stale.Id, stale.JobType, default)))!;

        Assert.Equal(stale.Id, claimed.Id);
        Assert.Equal(2, claimed.Attempts);
        Assert.Equal(1, claimed.Progress);
        using var expected = JsonDocument.Parse(checkpoint);
        using var actual = JsonDocument.Parse(claimed.ResultJson!);
        Assert.True(JsonElement.DeepEquals(expected.RootElement, actual.RootElement));
    }

    [Fact]
    public async Task Reclaimed_import_preserves_its_row_checkpoint()
    {
        var checkpoint = new ImportCheckpoint(750, 2, 600, 100, 25, 25);
        var stale = await AddAsync(new JobEntity
        {
            JobType = JobType.Import,
            RequestedBy = 42,
            Status = JobStatus.Processing,
            Attempts = 1,
            LeaseId = Guid.NewGuid(),
            LeaseExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            Progress = checkpoint.RowsRead,
            ResultJson = checkpoint.Serialize()
        });

        var claimed = (await UseQueueAsync(queue => queue.TryClaimAsync(stale.Id, stale.JobType, default)))!;

        Assert.Equal(stale.Id, claimed.Id);
        Assert.Equal(2, claimed.Attempts);
        Assert.Equal(checkpoint.RowsRead, claimed.Progress);
        Assert.Equal(checkpoint, ImportCheckpoint.Restore(claimed));
    }

    [Fact]
    public async Task Exhausted_abandoned_job_becomes_failed()
    {
        var job = await AddAsync(new JobEntity
        {
            JobType = JobType.Export,
            Status = JobStatus.Processing,
            Attempts = 3,
            LeaseExpiresAt = DateTime.UtcNow.AddMinutes(-1)
        });
        Assert.Null(await UseQueueAsync(queue => queue.TryClaimAsync(job.Id, job.JobType, default)));
        Assert.Equal(JobStatus.Failed, (await GetAsync(job.Id)).Status);
    }

    private async Task<JobEntity> AddAsync(JobEntity? job = null)
    {
        job ??= new JobEntity { JobType = JobType.Export, RequestedBy = 42 };
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        db.Jobs.Add(job);
        await db.SaveChangesAsync();
        return job;
    }

    private async Task<JobEntity> GetAsync(long id)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        return await db.Jobs.SingleAsync(job => job.Id == id);
    }

    private async Task<TResult> UseQueueAsync<TResult>(Func<IJobQueue, Task<TResult>> action)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
        return await action(queue);
    }
}
