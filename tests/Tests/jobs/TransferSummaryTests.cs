using System.Text.Json;
using Jobs.Application.Configurations;
using Jobs.Application.Exports;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Jobs.Application.Services;
using Jobs.Domain.Entities;
using Jobs.Infrastructure.Persistence;
using Contracts.Protos.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Tests;

[Collection("job_api")]
public sealed class TransferSummaryTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => host.StopWorkerAsync();

    [Fact]
    public async Task Counts_the_transfers_of_every_person_and_lists_the_latest_failures()
    {
        await AddAsync(
            Job(JobType.Export, 1, JobStatus.Pending),
            Job(JobType.Export, 2, JobStatus.Processing),
            Job(JobType.Export, 1, JobStatus.Completed),
            Job(JobType.Import, 2, JobStatus.Completed, refusedRows: 0),
            Job(JobType.Import, 3, JobStatus.Completed, refusedRows: 4),
            Job(JobType.Export, 1, JobStatus.Failed, "users", minutesAgo: 30),
            Job(JobType.Import, 3, JobStatus.Failed, "posts", minutesAgo: 10),
            Job(JobType.Broadcast, 1, JobStatus.Failed));
        await using var scope = host.Host.Services.CreateAsyncScope();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "settings:1");

        var summary = (await scope.ServiceProvider.GetRequiredService<TransferSummaryService>()
            .GetAsync(new TransferSummaryQuery())).ShouldSucceed();

        Assert.Equal((1, 1, 3, 2, 1),
            (summary.Waiting, summary.Running, summary.Completed, summary.Failed, summary.WithRowErrors));
        Assert.Equal(
            [("Import", "posts", "It broke."), ("Export", "users", "It broke.")],
            summary.Problems.Select(problem => (problem.JobType, problem.ResourceType, problem.Error)));
        // The reader of this report may have no right to the data itself.
        Assert.DoesNotContain("private-name", summary.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, 24)]
    [InlineData(false, 0)]
    public async Task Says_how_long_finished_transfers_are_kept(bool cleanupEnabled, int expectedHours)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "settings:1");
        var service = ActivatorUtilities.CreateInstance<TransferSummaryService>(scope.ServiceProvider,
            Options.Create(new JobsOptions { CleanupEnabled = cleanupEnabled, CleanupRetentionHours = 24 }));

        var summary = (await service.GetAsync(new TransferSummaryQuery())).ShouldSucceed();

        Assert.Equal(expectedHours, summary.RetentionHours);
    }

    [Fact]
    public async Task A_damaged_job_does_not_hide_the_report()
    {
        var damaged = Job(JobType.Export, 1, JobStatus.Failed);
        damaged.RequestJson = "null";
        var unreadableResult = Job(JobType.Import, 1, JobStatus.Completed);
        unreadableResult.ResultJson = "[]";
        await AddAsync(damaged, unreadableResult);
        await using var scope = host.Host.Services.CreateAsyncScope();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "settings:1");

        var summary = (await scope.ServiceProvider.GetRequiredService<TransferSummaryService>()
            .GetAsync(new TransferSummaryQuery())).ShouldSucceed();

        Assert.Equal((1, 1, 0), (summary.Failed, summary.Completed, summary.WithRowErrors));
        Assert.Equal(string.Empty, Assert.Single(summary.Problems).ResourceType);
    }

    [Fact]
    public async Task Needs_the_right_to_read_settings()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "users:31", "settings:4");

        var result = await scope.ServiceProvider.GetRequiredService<TransferSummaryService>()
            .GetAsync(new TransferSummaryQuery());

        Assert.Equal(403, Assert.Single(result.Errors).StatusCode);
    }

    private async Task AddAsync(params JobEntity[] jobs)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        db.Jobs.AddRange(jobs);
        await db.SaveChangesAsync();
    }

    private static JobEntity Job(JobType type, long requestedBy, JobStatus status, string resource = "roles",
        int refusedRows = 0, int minutesAgo = 60) => new()
    {
        JobType = type,
        RequestedBy = requestedBy,
        Status = status,
        CreatedAt = DateTime.UtcNow.AddMinutes(-minutesAgo),
        FileName = "private-name.csv",
        Error = status == JobStatus.Failed ? "It broke." : null,
        ResultJson = type == JobType.Import ? (ImportCheckpoint.Empty with { Failed = refusedRows }).Serialize() : null,
        RequestJson = type switch
        {
            JobType.Export => JsonSerializer.Serialize(
                new CreateExportJob("test", resource, "csv", "grpc", "/test", "test", "test", [], "{}")),
            JobType.Import => JsonSerializer.Serialize(new CreateImportJob(
                1, resource, "csv", ImportMode.Continue, 1, "private-name.csv", "private-name.csv", 10, new string('A', 64))),
            _ => "{}"
        }
    };
}
