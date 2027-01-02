using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Jobs.Application.Broadcasts;
using Jobs.Application.Workers;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Jobs.Infrastructure.Persistence;
using Jobs.Infrastructure.Sinks;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

[Collection("job_api")]
public sealed class BroadcastFlowTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => host.StopWorkerAsync();

    [Fact]
    public async Task Preview_renders_the_same_liquid_model_used_by_the_worker()
    {
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts/preview", new
        {
            channel = "email",
            subject = "Hello {{ recipient.email }}",
            content = "<p>{{ recipient.displayName }}|{{ recipient.address }}|{{ broadcast.channel }}|{{ broadcast.subject }}</p>",
            recipientAddress = "Preview@Example.com",
            recipientDisplayName = "Preview User"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = document.RootElement.GetProperty("data");
        Assert.Equal("Hello preview@example.com", data.GetProperty("subject").GetString());
        Assert.Equal(
            "<p>Preview User|preview@example.com|email|Hello preview@example.com</p>",
            data.GetProperty("content").GetString());
    }

    [Fact]
    public async Task Worker_personalizes_each_recipient_and_reports_partial_failures()
    {
        host.BroadcastPublisher.FailFor("failed@example.com");
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel = "email",
            subject = "Hello {{ recipient.displayName }}",
            content = "<p>{{ recipient.id }}|{{ recipient.email }}|{{ broadcast.channel }}</p>",
            recipients = new[]
            {
                new { subscriberId = 101, address = "Success@Example.com", displayName = "Alice" },
                new { subscriberId = 202, address = "failed@example.com", displayName = "Bob" }
            }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var createdData = created.RootElement.GetProperty("data");
        var jobId = long.Parse(createdData.GetProperty("id").GetString()!);
        Assert.Equal("Broadcast", createdData.GetProperty("jobType").GetString());
        Assert.Equal("broadcasts", createdData.GetProperty("resourceType").GetString());
        Assert.Equal("email", createdData.GetProperty("format").GetString());

        await host.StartWorkerAsync();
        var job = await WaitForTerminalJobAsync(jobId);

        Assert.Equal(JobStatus.Completed, job.Status);
        Assert.Equal(2, job.Progress);
        Assert.NotNull(job.ResultJson);
        var result = JsonSerializer.Deserialize<BroadcastJobResult>(
            job.ResultJson!,
            JsonSerializerOptions.Web)!;
        Assert.Equal(2, result.Total);
        Assert.Equal(1, result.Succeeded);
        Assert.Equal(1, result.Failed);
        Assert.Equal("failed@example.com", Assert.Single(result.Failures).Address);
        Assert.DoesNotContain("publish-secret-error", job.ResultJson);

        Assert.Equal(2, host.BroadcastPublisher.Attempts.Count);
        var published = Assert.Single(host.BroadcastPublisher.Published);
        Assert.Equal("success@example.com", published.Address);
        Assert.Equal(jobId, published.BroadcastId);
        Assert.Equal(1, published.Position);
        Assert.Equal("Alice", published.DisplayName);
        Assert.Equal("Hello Alice", published.Subject);
        Assert.Equal("<p>101|success@example.com|email</p>", published.Content);

        using var statusResponse = await client.GetAsync($"/api/jobs/{jobId}");
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        using var status = JsonDocument.Parse(await statusResponse.Content.ReadAsStringAsync());
        var statusData = status.RootElement.GetProperty("data");
        Assert.Equal("Completed", statusData.GetProperty("status").GetString());
        using var statusResult = JsonDocument.Parse(
            statusData.GetProperty("resultJson").GetString()!);
        Assert.Equal(1, statusResult.RootElement.GetProperty("succeeded").GetInt32());
    }

    [Fact]
    public async Task Broadcast_socket_pushes_snapshot_and_progress_without_polling()
    {
        var request = new CreateBroadcastJob(
            BroadcastChannel.Email,
            "Realtime newsletter",
            "<p>Hello {{ recipient.email }}</p>",
            [new BroadcastJobRecipient(1, "socket@example.com", null)],
            DateTime.UtcNow);
        var job = await AddJobAsync(new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 42,
            RequestJson = BroadcastJobSerializer.Serialize(request)
        });
        var socketClient = host.Host.Server.CreateWebSocketClient();
        using var socket = await socketClient.ConnectAsync(new Uri("ws://localhost/ws/broadcasts"), default);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        await SendSocketJsonAsync(socket, new { type = "authenticate", accessToken = Token(host.Rsa) }, deadline.Token);
        using var ready = await ReceiveSocketJsonAsync(socket, deadline.Token);
        Assert.Equal("ready", ready.RootElement.GetProperty("type").GetString());
        await SendSocketJsonAsync(socket, new { type = "watch", jobIds = new[] { job.Id.ToString() } }, deadline.Token);
        using var pending = await ReceiveSocketJsonAsync(socket, deadline.Token);
        Assert.Equal("Pending", pending.RootElement.GetProperty("status").GetString());
        Assert.Equal("email", pending.RootElement.GetProperty("channel").GetString());

        var claimed = (await UseQueueAsync(queue => queue.TryClaimAsync(job.Id, job.JobType, deadline.Token)))!;
        using (var scope = host.Host.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<BroadcastJobProcessor>()
                .ProcessAsync(claimed, deadline.Token);

        var sawProcessing = false;
        while (true)
        {
            using var update = await ReceiveSocketJsonAsync(socket, deadline.Token);
            var status = update.RootElement.GetProperty("status").GetString();
            sawProcessing |= status == "Processing";
            if (status != "Completed") continue;
            Assert.True(sawProcessing);
            Assert.Equal(1, update.RootElement.GetProperty("rowsWritten").GetInt64());
            Assert.Equal(1, update.RootElement.GetProperty("succeeded").GetInt32());
            break;
        }
    }

    [Fact]
    public async Task Reclaimed_worker_resumes_after_the_last_durable_recipient_checkpoint()
    {
        var request = new CreateBroadcastJob(
            BroadcastChannel.Email,
            "Hello {{ recipient.displayName }}",
            "<p>{{ recipient.id }}|{{ recipient.email }}</p>",
            [
                new BroadcastJobRecipient(101, "first@example.com", "First"),
                new BroadcastJobRecipient(202, "second@example.com", "Second")
            ],
            DateTime.UtcNow);
        var checkpoint = new BroadcastJobResult(2, 1, 0, []);
        var stale = await AddJobAsync(new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 42,
            RequestJson = BroadcastJobSerializer.Serialize(request),
            Status = JobStatus.Processing,
            Progress = 1,
            Attempts = 1,
            LeaseId = Guid.NewGuid(),
            LeaseExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            ResultJson = BroadcastJobSerializer.SerializeResult(checkpoint)
        });
        var claimed = (await UseQueueAsync(queue => queue.TryClaimAsync(stale.Id, stale.JobType, default)))!;

        using (var scope = host.Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<BroadcastJobProcessor>()
                .ProcessAsync(claimed, CancellationToken.None);
        }

        var completed = await GetJobAsync(stale.Id);
        Assert.Equal(JobStatus.Completed, completed.Status);
        Assert.Equal(2, completed.Progress);
        var published = Assert.Single(host.BroadcastPublisher.Published);
        Assert.Equal("second@example.com", published.Address);
        Assert.Equal(2, published.Position);
        Assert.Equal(stale.Id, published.BroadcastId);
        Assert.Equal("Hello Second", published.Subject);
        var result = BroadcastJobSerializer.ParseResult(completed.ResultJson)!;
        Assert.Equal(2, result.Succeeded);
        Assert.Equal(0, result.Failed);
    }

    [Fact]
    public async Task Every_failed_delivery_marks_the_job_failed_but_keeps_result_counts()
    {
        host.BroadcastPublisher.FailFor("first@example.com", "second@example.com");
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel = "email",
            subject = "Hello",
            content = "<p>Hello {{ recipient.email }}</p>",
            recipients = new[]
            {
                new { subscriberId = 1, address = "first@example.com" },
                new { subscriberId = 2, address = "second@example.com" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var jobId = long.Parse(
            created.RootElement.GetProperty("data").GetProperty("id").GetString()!);

        await host.StartWorkerAsync();
        var job = await WaitForTerminalJobAsync(jobId);

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal(2, job.Progress);
        Assert.DoesNotContain("publish-secret-error", job.Error ?? string.Empty);
        Assert.DoesNotContain("publish-secret-error", job.ResultJson ?? string.Empty);
        var result = BroadcastJobSerializer.ParseResult(job.ResultJson)!;
        Assert.Equal(2, result.Total);
        Assert.Equal(0, result.Succeeded);
        Assert.Equal(2, result.Failed);
        Assert.Equal(2, result.Failures.Count);
    }

    [Theory]
    [InlineData(false, "notifications:4", HttpStatusCode.Unauthorized)]
    [InlineData(true, "notifications:1", HttpStatusCode.Forbidden)]
    public async Task Unauthorized_requests_do_not_create_broadcast_jobs(
        bool authenticated,
        string permission,
        HttpStatusCode expected)
    {
        var client = host.GatewayClient;
        if (authenticated)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                Token(host.Rsa, permission: permission));

        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", ValidRequest());

        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(await GetJobsAsync());
    }

    [Theory]
    [InlineData("sms")]
    [InlineData("zns")]
    public async Task Future_channels_are_rejected_until_a_sender_is_registered(string channel)
    {
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel,
            subject = "Hello",
            content = "<p>Hello</p>",
            recipients = new[] { new { subscriberId = 0, address = "recipient" } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetJobsAsync());
    }

    [Fact]
    public async Task Telegram_broadcast_uses_user_ids_as_recipient_addresses()
    {
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel = "telegram",
            subject = "Bài viết mới",
            content = "Xin chào {{ recipient.displayName }}",
            recipients = new[]
            {
                new { subscriberId = 501, address = "123456789", displayName = "Telegram Reader" }
            }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var jobId = long.Parse(created.RootElement.GetProperty("data").GetProperty("id").GetString()!);

        await host.StartWorkerAsync();
        var job = await WaitForTerminalJobAsync(jobId);

        Assert.Equal(JobStatus.Completed, job.Status);
        var published = Assert.Single(host.TelegramBroadcastPublisher.Published);
        Assert.Equal(jobId, published.BroadcastId);
        Assert.Equal(1, published.Position);
        Assert.Equal("123456789", published.Address);
        Assert.Equal("Telegram Reader", published.DisplayName);
        Assert.Equal("Bài viết mới", published.Subject);
        Assert.Equal("Xin chào Telegram Reader", published.Content);
    }

    [Theory]
    [InlineData("telegram-user")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task Telegram_broadcast_rejects_invalid_user_ids(string address)
    {
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel = "telegram",
            subject = "Hello",
            content = "Hello",
            recipients = new[] { new { subscriberId = 0, address } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetJobsAsync());
    }

    [Fact]
    public async Task Invalid_liquid_is_rejected_before_a_job_is_created()
    {
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel = "email",
            subject = "Hello",
            content = "{% if recipient.email %}<p>missing endif</p>",
            recipients = new[] { new { subscriberId = 1, address = "valid@example.com" } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetJobsAsync());
    }

    [Fact]
    public async Task Scheduled_broadcast_is_persisted_and_returned_without_being_claimed_early()
    {
        var scheduledAt = DateTime.UtcNow.AddHours(1);
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel = "email",
            subject = "Scheduled newsletter",
            content = "<p>Hello</p>",
            scheduledAt,
            recipients = new[] { new { subscriberId = 1, address = "valid@example.com" } }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = document.RootElement.GetProperty("data");
        Assert.Equal("Pending", data.GetProperty("status").GetString());
        var returnedSchedule = data.GetProperty("scheduledAt").GetDateTime();
        Assert.InRange(returnedSchedule, scheduledAt.AddSeconds(-1), scheduledAt.AddSeconds(1));

        var stored = Assert.Single(await GetJobsAsync());
        Assert.NotNull(stored.ScheduledAt);
        Assert.InRange(stored.ScheduledAt.Value, scheduledAt.AddSeconds(-1), scheduledAt.AddSeconds(1));
        Assert.Null(await UseQueueAsync(queue => queue.TryClaimAsync(stored.Id, stored.JobType, default)));
    }

    [Fact]
    public async Task Past_broadcast_schedule_is_rejected()
    {
        var client = AuthorizedClient();
        using var response = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel = "email",
            subject = "Late newsletter",
            content = "<p>Hello</p>",
            scheduledAt = DateTime.UtcNow.AddMinutes(-1),
            recipients = new[] { new { subscriberId = 1, address = "valid@example.com" } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await GetJobsAsync());
    }

    [Fact]
    public async Task Notification_reader_can_list_and_view_broadcasts_created_by_another_admin()
    {
        var scheduledAt = DateTime.UtcNow.AddHours(2);
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token(host.Rsa, userId: 71, permission: "notifications:4"));
        using var createResponse = await client.PostAsJsonAsync("/api/jobs/broadcasts", new
        {
            channel = "email",
            subject = "Admin newsletter",
            content = "<h1>Hello {{ recipient.email }}</h1>",
            scheduledAt,
            recipients = new[]
            {
                new { subscriberId = 101, address = "reader@example.com", displayName = "Reader" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        using var created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var jobId = created.RootElement.GetProperty("data").GetProperty("id").GetString()!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token(host.Rsa, userId: 88, permission: "notifications:1"));
        await IndexBroadcastAsync(long.Parse(jobId));
        using var listResponse = await client.GetAsync(
            "/api/jobs/broadcasts?limit=20&status=Pending&isScheduled=true");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var catalog = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
        var item = Assert.Single(catalog.RootElement.GetProperty("data")
            .GetProperty("broadcasts").EnumerateArray());
        Assert.Equal(jobId, item.GetProperty("id").GetString());
        Assert.Equal("Admin newsletter", item.GetProperty("subject").GetString());
        Assert.Equal(1, item.GetProperty("recipientCount").GetInt32());
        Assert.Equal(71, item.GetProperty("requestedBy").GetInt64());

        using var detailResponse = await client.GetAsync($"/api/jobs/broadcasts/{jobId}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        var detailData = detail.RootElement.GetProperty("data");
        Assert.Equal("<h1>Hello {{ recipient.email }}</h1>",
            detailData.GetProperty("content").GetString());
        var recipient = Assert.Single(detailData.GetProperty("recipients").EnumerateArray());
        Assert.Equal("reader@example.com", recipient.GetProperty("address").GetString());
        Assert.Equal("Reader", recipient.GetProperty("displayName").GetString());

        var socketClient = host.Host.Server.CreateWebSocketClient();
        using var socket = await socketClient.ConnectAsync(new Uri("ws://localhost/ws/broadcasts"), default);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await SendSocketJsonAsync(socket, new
        {
            type = "authenticate",
            accessToken = Token(host.Rsa, userId: 88, permission: "notifications:1")
        }, deadline.Token);
        using var ready = await ReceiveSocketJsonAsync(socket, deadline.Token);
        Assert.Equal("ready", ready.RootElement.GetProperty("type").GetString());
        await SendSocketJsonAsync(socket, new { type = "watch", jobIds = new[] { jobId } }, deadline.Token);
        using var state = await ReceiveSocketJsonAsync(socket, deadline.Token);
        Assert.Equal(jobId, state.RootElement.GetProperty("jobId").GetString());
        Assert.Equal("Pending", state.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Notification_admin_can_delete_finished_broadcasts_but_not_active_jobs()
    {
        var now = DateTime.UtcNow;
        var completed = await AddJobAsync(new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 41,
            Status = JobStatus.Completed,
            CompletedAt = now,
            RequestJson = "{}"
        });
        var failed = await AddJobAsync(new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 42,
            Status = JobStatus.Failed,
            CompletedAt = now,
            RequestJson = "{}"
        });
        var pending = await AddJobAsync(new JobEntity
        {
            JobType = JobType.Broadcast,
            RequestedBy = 43,
            Status = JobStatus.Pending,
            RequestJson = "{}"
        });
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token(host.Rsa, userId: 99, permission: "notifications:8"));

        using var deleteOne = new HttpRequestMessage(
            HttpMethod.Delete,
            $"/api/jobs/broadcasts/{completed.Id}");
        using var deleteOneResponse = await client.SendAsync(deleteOne);
        Assert.Equal(HttpStatusCode.OK, deleteOneResponse.StatusCode);
        Assert.DoesNotContain(await GetJobsAsync(), job => job.Id == completed.Id);

        using var deleteMany = new HttpRequestMessage(
            HttpMethod.Delete,
            "/api/jobs/broadcasts/batch")
        {
            Content = JsonContent.Create(new
            {
                ids = new[] { failed.Id.ToString(), long.MaxValue.ToString() }
            })
        };
        using var deleteManyResponse = await client.SendAsync(deleteMany);
        Assert.Equal(HttpStatusCode.OK, deleteManyResponse.StatusCode);
        using var batchResult = JsonDocument.Parse(await deleteManyResponse.Content.ReadAsStringAsync());
        Assert.Equal(1, batchResult.RootElement.GetProperty("data").GetProperty("deletedCount").GetInt64());
        Assert.DoesNotContain(await GetJobsAsync(), job => job.Id == failed.Id);

        using var deleteActive = new HttpRequestMessage(
            HttpMethod.Delete,
            $"/api/jobs/broadcasts/{pending.Id}");
        using var deleteActiveResponse = await client.SendAsync(deleteActive);
        Assert.Equal(HttpStatusCode.Conflict, deleteActiveResponse.StatusCode);
        Assert.Contains(await GetJobsAsync(), job => job.Id == pending.Id);
    }

    [Fact]
    public async Task Waiting_broadcast_can_be_cancelled_and_is_never_sent()
    {
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", Token(host.Rsa, userId: 99, permission: "notifications:12"));
        // Far away, so that the worker of the test host leaves it alone.
        var waiting = await AddJobAsync(new JobEntity
        {
            JobType = JobType.Broadcast, RequestedBy = 41, ScheduledAt = DateTime.UtcNow.AddDays(1)
        });
        var sent = await AddJobAsync(new JobEntity
        {
            JobType = JobType.Broadcast, RequestedBy = 41, Status = JobStatus.Completed, CompletedAt = DateTime.UtcNow
        });

        using var cancelled = await client.PostAsync($"/api/jobs/broadcasts/{waiting.Id}/cancel", null);
        using var again = await client.PostAsync($"/api/jobs/broadcasts/{waiting.Id}/cancel", null);
        using var tooLate = await client.PostAsync($"/api/jobs/broadcasts/{sent.Id}/cancel", null);
        using var unknown = await client.PostAsync($"/api/jobs/broadcasts/{long.MaxValue}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, tooLate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        var job = Assert.Single(await GetJobsAsync(), job => job.Id == waiting.Id);
        Assert.Equal(JobStatus.Cancelled, job.Status);
        Assert.NotNull(job.CompletedAt);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        await db.Jobs.Where(row => row.Id == waiting.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ScheduledAt, DateTime.UtcNow.AddMinutes(-1)));
        Assert.Null(await scope.ServiceProvider.GetRequiredService<Jobs.Domain.Interfaces.IJobQueue>()
            .TryClaimAsync(waiting.Id, JobType.Broadcast, CancellationToken.None));

        using var deleted = await client.DeleteAsync($"/api/jobs/broadcasts/{waiting.Id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
    }

    private HttpClient AuthorizedClient()
    {
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token(host.Rsa));
        return client;
    }

    private async Task<JobEntity> WaitForTerminalJobAsync(long id)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            await using var scope = host.Host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
            var job = await db.Jobs.AsNoTracking().SingleAsync(
                candidate => candidate.Id == id,
                timeout.Token);
            if (job.Status is JobStatus.Completed or JobStatus.Failed) return job;
            await Task.Delay(50, timeout.Token);
        }
    }

    private async Task<JobEntity> AddJobAsync(JobEntity job)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        db.Jobs.Add(job);
        await db.SaveChangesAsync();
        return job;
    }

    private async Task<JobEntity> GetJobAsync(long id)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        return await db.Jobs.AsNoTracking().SingleAsync(candidate => candidate.Id == id);
    }

    private async Task IndexBroadcastAsync(long id)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var searchService = scope.ServiceProvider
            .GetRequiredService<BroadcastJobSearchService>();
        var aggregate = await searchService.GetAggregateDataAsync(
            new BroadcastJobCdcEvent { Id = id });
        await searchService.IndexToElsAsync(aggregate);
        await searchService.RefreshAsync();
    }

    private async Task<TResult> UseQueueAsync<TResult>(Func<IJobQueue, Task<TResult>> action)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IJobQueue>());
    }

    private async Task<List<JobEntity>> GetJobsAsync()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        return await db.Jobs.AsNoTracking().ToListAsync();
    }

    private static object ValidRequest() => new
    {
        channel = "email",
        subject = "Hello",
        content = "<p>Hello</p>",
        recipients = new[] { new { subscriberId = 1, address = "valid@example.com" } }
    };

    private static string Token(
        RSA rsa,
        long userId = 42,
        string permission = "notifications:4") =>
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

    private static Task SendSocketJsonAsync(
        WebSocket socket, object payload, CancellationToken cancellationToken)
    {
        var content = JsonSerializer.SerializeToUtf8Bytes(payload);
        return socket.SendAsync(content, WebSocketMessageType.Text, true, cancellationToken);
    }

    private static async Task<JsonDocument> ReceiveSocketJsonAsync(
        WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        using var content = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken);
            Assert.NotEqual(WebSocketMessageType.Close, result.MessageType);
            content.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
                return JsonDocument.Parse(Encoding.UTF8.GetString(content.ToArray()));
        }
    }
}
