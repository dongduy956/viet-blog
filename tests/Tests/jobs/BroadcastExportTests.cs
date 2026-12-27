using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Contracts.Configurations;
using Contracts.Protos.Jobs;
using Jobs.Application.Broadcasts;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Infrastructure.Persistence;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

[Collection("job_api")]
public sealed class BroadcastExportTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public void broadcast_export_definition_is_registered()
    {
        var definition = new ExportDefinitionRegistry().Get("broadcasts");

        Assert.Equal(typeof(BroadcastListParams), definition.RequestType);
        Assert.Equal(typeof(BroadcastRecord), definition.ResponseType);
        Assert.Equal("jobs", definition.Source);
        Assert.Equal("jobs.BroadcastExportGrpcService", definition.ServiceName);
        Assert.Equal("StreamBroadcasts", definition.MethodName);
        Assert.Equal(16, definition.Columns.Count);
        Assert.Equal("RequestedByName", Assert.Single(
            definition.Columns,
            column => column.Header == "Người tạo").Path);
    }

    [Fact]
    public async Task gateway_creates_broadcast_export_with_current_filters()
    {
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token(host.Rsa));

        using var response = await client.PostAsJsonAsync(
            "/api/jobs/broadcasts/export/jobs",
            new
            {
                jobId = "42",
                status = "Pending",
                isScheduled = true,
                createdAtFrom = DateTime.UtcNow.AddDays(-7),
                createdAtTo = DateTime.UtcNow,
                format = "xlsx"
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var jobId = long.Parse(document.RootElement
            .GetProperty("data")
            .GetProperty("id")
            .GetString()!);

        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        var entity = await db.Jobs.SingleAsync(job => job.Id == jobId);
        var export = ExportJobSerializer.Parse(entity);
        var filters = JsonParser.Default.Parse<BroadcastListParams>(export.RequestJson);

        Assert.Equal(JobType.Export, entity.JobType);
        Assert.Equal("broadcasts", export.Definition);
        Assert.Equal("broadcasts", export.ResourceType);
        Assert.Equal("jobs", export.Source);
        Assert.Equal("http://localhost:5005", export.SourceUrl);
        Assert.Equal("StreamBroadcasts", export.MethodName);
        Assert.Equal("42", filters.JobId);
        Assert.Equal("Pending", filters.Status);
        Assert.True(filters.IsScheduled);

        using var statusResponse = await client.GetAsync($"/api/jobs/{jobId}");
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
    }

    [Fact]
    public async Task broadcast_export_source_authenticates_and_streams_across_pages()
    {
        var now = DateTime.UtcNow;
        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
            db.Jobs.AddRange(Enumerable.Range(0, 105).Select(index => new JobEntity
            {
                JobType = JobType.Broadcast,
                RequestedBy = 42,
                RequestJson = BroadcastJobSerializer.Serialize(new CreateBroadcastJob(
                    BroadcastChannel.Email,
                    $"Export {index:D3}",
                    "Hello",
                    [new BroadcastJobRecipient(index + 1, $"reader-{index}@example.com", "Reader")],
                    now)),
                Status = JobStatus.Completed,
                Progress = 1,
                ResultJson = JsonSerializer.Serialize(new BroadcastJobResult(1, 1, 0, [])),
                CreatedAt = now.AddSeconds(-index),
                UpdatedAt = now.AddSeconds(-index),
                CompletedAt = now.AddSeconds(-index)
            }));
            await db.SaveChangesAsync();

            var jobs = scope.ServiceProvider.GetRequiredService<IJobService>();
            var catalog = (await jobs.ListBroadcastsForExportAsync(
                new BroadcastListParams { Limit = 100 })).ShouldSucceed();
            Assert.All(catalog.Broadcasts, broadcast =>
                Assert.Equal("User 42", broadcast.RequestedByName));
        }

        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new BroadcastExportGrpcService.BroadcastExportGrpcServiceClient(channel);
        var headers = new Metadata
        {
            { ExportSourceOptions.KeyHeader, new string('k', 32) }
        };
        using var call = client.StreamBroadcasts(new BroadcastListParams(), headers);
        var rows = new List<BroadcastRecord>();
        await foreach (var row in call.ResponseStream.ReadAllAsync())
            rows.Add(row);

        Assert.Equal(105, rows.Count);
        Assert.All(rows, row => Assert.StartsWith("Export ", row.Subject));
        Assert.All(rows, row => Assert.Equal("User 42", row.RequestedByName));
    }

    [Fact]
    public async Task broadcast_export_source_rejects_an_invalid_service_key()
    {
        using var channel = GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new BroadcastExportGrpcService.BroadcastExportGrpcServiceClient(channel);
        using var call = client.StreamBroadcasts(
            new BroadcastListParams(),
            new Metadata { { ExportSourceOptions.KeyHeader, "invalid" } });

        Assert.True(await call.ResponseStream.MoveNext());
        Assert.False(call.ResponseStream.Current.Result.Success);
        Assert.Equal(401, call.ResponseStream.Current.Result.StatusCode);
        Assert.False(await call.ResponseStream.MoveNext());
    }

    private static string Token(RSA rsa) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "app-auth",
            "app-services",
            [
                new Claim(ClaimTypes.NameIdentifier, "42"),
                new Claim("perm", "notifications:1")
            ],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(
                new RsaSecurityKey(rsa),
                SecurityAlgorithms.RsaSha256)));
}
