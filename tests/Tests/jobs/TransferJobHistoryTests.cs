using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Contracts.Protos.Jobs;
using Jobs.Application.Exports;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

[Collection("job_api")]
public sealed class TransferJobHistoryTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => host.StopWorkerAsync();

    [Fact]
    public async Task Rejects_unauthenticated_requests()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IJobService>();

        var result = await service.ListTransfersAsync(new TransferJobQuery { Limit = 20 });

        Assert.False(result.IsSuccess);
        Assert.Equal(401, Assert.Single(result.Errors).StatusCode);
    }

    [Fact]
    public async Task Returns_owned_authorized_transfers_in_descending_order_and_skips_invalid_metadata()
    {
        var now = DateTime.UtcNow;
        var ownedExport = ExportJob(1, "roles", now.AddMinutes(-3));
        var inaccessibleImport = ImportJob(1, "users", now.AddMinutes(-2));
        var ownedImport = ImportJob(1, "roles", now.AddMinutes(-1));
        var invalidMetadata = new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = 1,
            RequestJson = "null",
            CreatedAt = now,
        };
        var anotherUsersJob = ExportJob(2, "roles", now.AddMinutes(1));
        var broadcast = new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 1,
            RequestJson = "{}",
            CreatedAt = now.AddMinutes(2),
        };
        await AddAsync(ownedExport, inaccessibleImport, ownedImport, invalidMetadata, anotherUsersJob, broadcast);

        await using var scope = host.Host.Services.CreateAsyncScope();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "roles:1");
        var service = scope.ServiceProvider.GetRequiredService<IJobService>();

        var result = await service.ListTransfersAsync(new TransferJobQuery { Limit = 20 });

        Assert.True(result.IsSuccess);
        Assert.Collection(
            result.Value!.Jobs,
            job =>
            {
                Assert.Equal(ownedImport.Id.ToString(), job.Id);
                Assert.Equal("Import", job.JobType);
                Assert.Equal("roles", job.ResourceType);
            },
            job =>
            {
                Assert.Equal(ownedExport.Id.ToString(), job.Id);
                Assert.Equal("Export", job.JobType);
                Assert.Equal("roles", job.ResourceType);
            });
    }

    [Fact]
    public async Task Clamps_requested_limit_to_fifty()
    {
        var jobs = Enumerable.Range(0, 55)
            .Select(index => ExportJob(1, "roles", DateTime.UtcNow.AddSeconds(index)))
            .ToArray();
        await AddAsync(jobs);

        await using var scope = host.Host.Services.CreateAsyncScope();
        using var currentUser = CurrentUserTestContext.Use(scope.ServiceProvider, "roles:1");
        var service = scope.ServiceProvider.GetRequiredService<IJobService>();

        var result = await service.ListTransfersAsync(new TransferJobQuery { Limit = 500 });

        Assert.True(result.IsSuccess);
        Assert.Equal(50, result.Value!.Jobs.Count);
        Assert.Equal(jobs[^1].Id.ToString(), result.Value.Jobs[0].Id);
        Assert.Equal(jobs[5].Id.ToString(), result.Value.Jobs[^1].Id);
    }

    [Fact]
    public async Task Gateway_history_scopes_owner_filters_permissions_and_clamps_limit()
    {
        var now = DateTime.UtcNow.AddHours(-1);
        var ownedRoles = Enumerable.Range(0, 55)
            .Select(index => ExportJob(1, "roles", now.AddSeconds(index)))
            .ToArray();
        var inaccessibleUsers = ImportJob(1, "users", now.AddMinutes(2));
        var invalidMetadata = new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = 1,
            RequestJson = "null",
            CreatedAt = now.AddMinutes(3),
        };
        var otherUsersJob = ExportJob(2, "roles", now.AddMinutes(4));
        var broadcast = new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 1,
            RequestJson = "{}",
            CreatedAt = now.AddMinutes(5),
        };
        await AddAsync([.. ownedRoles, inaccessibleUsers, invalidMetadata, otherUsersJob, broadcast]);

        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token(host.Rsa, userId: 1, permission: "roles:1"));

        using var defaultResponse = await client.GetAsync("/api/jobs/history");
        Assert.Equal(HttpStatusCode.OK, defaultResponse.StatusCode);
        using var defaultPayload = JsonDocument.Parse(await defaultResponse.Content.ReadAsStringAsync());
        var defaultJobs = defaultPayload.RootElement.GetProperty("data").GetProperty("jobs");
        Assert.Equal(20, defaultJobs.GetArrayLength());
        Assert.Equal(ownedRoles[^1].Id.ToString(), defaultJobs[0].GetProperty("id").GetString());

        using var clampedResponse = await client.GetAsync("/api/jobs/history?limit=500");
        Assert.Equal(HttpStatusCode.OK, clampedResponse.StatusCode);
        using var clampedPayload = JsonDocument.Parse(await clampedResponse.Content.ReadAsStringAsync());
        var clampedJobs = clampedPayload.RootElement.GetProperty("data").GetProperty("jobs");
        Assert.Equal(50, clampedJobs.GetArrayLength());
        Assert.Equal(ownedRoles[^1].Id.ToString(), clampedJobs[0].GetProperty("id").GetString());
        Assert.Equal(ownedRoles[5].Id.ToString(), clampedJobs[49].GetProperty("id").GetString());
        Assert.All(
            clampedJobs.EnumerateArray(),
            job => Assert.Equal("roles", job.GetProperty("resourceType").GetString()));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token(host.Rsa, userId: 2, permission: "roles:1"));
        using var otherUserResponse = await client.GetAsync("/api/jobs/history?limit=50");
        Assert.Equal(HttpStatusCode.OK, otherUserResponse.StatusCode);
        using var otherUserPayload = JsonDocument.Parse(await otherUserResponse.Content.ReadAsStringAsync());
        var otherUserJobs = otherUserPayload.RootElement.GetProperty("data").GetProperty("jobs");
        Assert.Equal(1, otherUserJobs.GetArrayLength());
        Assert.Equal(otherUsersJob.Id.ToString(), otherUserJobs[0].GetProperty("id").GetString());
    }

    private async Task AddAsync(params JobEntity[] jobs)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        db.Jobs.AddRange(jobs);
        await db.SaveChangesAsync();
    }

    private static JobEntity ExportJob(long requestedBy, string resourceType, DateTime createdAt)
    {
        var request = new CreateExportJob(
            "test",
            resourceType,
            "csv",
            "grpc",
            "/test",
            "test",
            "test",
            [],
            "{}");
        return new JobEntity
        {
            JobType = JobType.Export,
            RequestedBy = requestedBy,
            RequestJson = JsonSerializer.Serialize(request),
            Status = JobStatus.Completed,
            FileName = $"{resourceType}.csv",
            CreatedAt = createdAt,
            CompletedAt = createdAt.AddSeconds(1),
        };
    }

    private static JobEntity ImportJob(long requestedBy, string resourceType, DateTime createdAt)
    {
        var request = new CreateImportJob(
            1,
            resourceType,
            "csv",
            ImportMode.Continue,
            1,
            "source.csv",
            "source.csv",
            10,
            new string('A', 64));
        return new JobEntity
        {
            JobType = JobType.Import,
            RequestedBy = requestedBy,
            RequestJson = JsonSerializer.Serialize(request),
            Status = JobStatus.Completed,
            ResultJson = ImportCheckpoint.Empty.Serialize(),
            CreatedAt = createdAt,
            CompletedAt = createdAt.AddSeconds(1),
        };
    }

    private static string Token(RSA rsa, long userId, string permission) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "app-auth",
            "app-services",
            [
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim("perm", permission)
            ],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(
                new RsaSecurityKey(rsa),
                SecurityAlgorithms.RsaSha256)));
}
