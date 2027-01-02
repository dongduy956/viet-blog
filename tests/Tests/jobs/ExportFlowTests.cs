using System.IdentityModel.Tokens.Jwt;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Contracts.Protos.Jobs;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Application.Workers;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Jobs.Infrastructure.Persistence;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;


namespace Tests;

[Collection("job_api")]
public sealed class ExportFlowTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => host.StopWorkerAsync();

    [Fact]
    public async Task Same_gateway_endpoint_returns_a_real_excel_workbook()
    {
        await host.StartWorkerAsync();
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(host.Rsa));
        using var response = await client.PostAsJsonAsync("/api/roles/export", new { format = "xlsx" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ExcelStreamWriter.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.EndsWith(".xlsx", response.Content.Headers.ContentDisposition?.FileNameStar);
        await using var content = await response.Content.ReadAsStreamAsync();
        using var archive = new ZipArchive(content, ZipArchiveMode.Read);
        using var worksheet = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var sheet = XDocument.Load(worksheet);
        XNamespace spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        Assert.Contains(sheet.Descendants(spreadsheet + "t"), cell => cell.Value == "=SUM(1)");
        var id = long.Parse(response.Headers.GetValues("X-Export-Job-Id").Single());
        var job = await GetJobAsync(id);
        var request = ExportJobSerializer.Parse(job);
        Assert.Equal("xlsx", request.Format);
        Assert.Equal(JobStatus.Completed, job.Status);
        Assert.Equal(2, job.Progress);
        Assert.Equal($"roles-{job.Id}.xlsx", job.FileName);
        Assert.EndsWith(".xlsx", job.FileKey);
        Assert.True(job.FileSize > 0);
        Assert.Null(job.ResultJson);
    }

    [Fact]
    public async Task Background_gateway_export_can_be_polled_and_downloaded()
    {
        await host.StartWorkerAsync();
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(host.Rsa));

        using var response = await client.PostAsJsonAsync("/api/roles/export/jobs", new
        {
            search = "  editor  ",
            isSystem = false,
            isActive = true,
            format = "csv"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var jobId = long.Parse(created.RootElement.GetProperty("data").GetProperty("id").GetString()!);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            using var statusResponse = await client.GetAsync($"/api/jobs/{jobId}", deadline.Token);
            Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
            using var status = JsonDocument.Parse(await statusResponse.Content.ReadAsStringAsync(deadline.Token));
            if (status.RootElement.GetProperty("data").GetProperty("status").GetString() == "Completed") break;
            await Task.Delay(50, deadline.Token);
        }
        using var download = await client.GetAsync($"/api/jobs/{jobId}/download", deadline.Token);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("text/csv", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        var content = await download.Content.ReadAsByteArrayAsync(deadline.Token);
        Assert.Equal(new byte[] { 239, 187, 191 }, content[..3]);
        Assert.Contains("Quản trị, \"\"nội dung\"\"", Encoding.UTF8.GetString(content));
        Assert.Contains("'=SUM(1)", Encoding.UTF8.GetString(content));
        var job = await GetJobAsync(jobId);
        Assert.Equal(JobStatus.Completed, job.Status);
        Assert.Equal(2, job.Progress);
        Assert.Equal(42, job.RequestedBy);
        var exportRequest = ExportJobSerializer.Parse(job);
        Assert.Equal("roles", exportRequest.ResourceType);
        Assert.Equal("http://localhost:5001", exportRequest.SourceUrl);
        Assert.Equal("auth.RoleExportGrpcService", exportRequest.ServiceName);
        Assert.Equal("StreamRoles", exportRequest.MethodName);
        var filters = JsonParser.Default.Parse<Contracts.Protos.Auth.RoleParams>(exportRequest.RequestJson);
        Assert.Equal("editor", filters.Search);
        Assert.False(filters.IsSystem);
        Assert.True(filters.IsActive);
        Assert.DoesNotContain("Bearer", job.RequestJson);
        Assert.Empty(Directory.GetFiles(host.StoragePath, "*.partial"));
    }

    [Fact]
    public async Task Background_user_gateway_export_can_be_polled_downloaded_and_requires_user_permission()
    {
        host.Source.Configure(resourceType: "users");
        await host.StartWorkerAsync();
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(host.Rsa, permission: "users:1"));

        using var response = await client.PostAsJsonAsync("/api/users/export/jobs", new
        {
            search = "  writer  ",
            isActive = false,
            roleIds = new[] { 7, 7, 3 },
            createdAtFrom = "2026-09-01T00:00:00Z",
            createdAtTo = "2026-09-24T23:59:59Z",
            format = "csv"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var createdData = created.RootElement.GetProperty("data");
        Assert.Equal("users", createdData.GetProperty("resourceType").GetString());
        var jobId = long.Parse(createdData.GetProperty("id").GetString()!);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            using var statusResponse = await client.GetAsync($"/api/jobs/{jobId}", deadline.Token);
            Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
            using var status = JsonDocument.Parse(await statusResponse.Content.ReadAsStringAsync(deadline.Token));
            if (status.RootElement.GetProperty("data").GetProperty("status").GetString() == "Completed") break;
            await Task.Delay(50, deadline.Token);
        }

        using var download = await client.GetAsync($"/api/jobs/{jobId}/download", deadline.Token);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.StartsWith("users-", download.Content.Headers.ContentDisposition?.FileNameStar);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(host.Rsa, permission: "roles:1"));
        using var forbiddenStatus = await client.GetAsync($"/api/jobs/{jobId}");
        using var forbiddenDownload = await client.GetAsync($"/api/jobs/{jobId}/download");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenStatus.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDownload.StatusCode);

        var job = await GetJobAsync(jobId);
        var exportRequest = ExportJobSerializer.Parse(job);
        Assert.Equal("users", exportRequest.ResourceType);
        Assert.Equal("auth.UserExportGrpcService", exportRequest.ServiceName);
        Assert.Equal("StreamUsers", exportRequest.MethodName);
        var filters = JsonParser.Default.Parse<Contracts.Protos.Auth.UserParams>(exportRequest.RequestJson);
        Assert.Equal("writer", filters.Search);
        Assert.False(filters.IsActive);
        Assert.Equal([7L, 3L], filters.RoleIds);
        Assert.Empty(Directory.GetFiles(host.StoragePath, "*.partial"));
    }

    [Fact]
    public async Task Export_socket_watch_returns_current_owned_job_state_without_http_status_polling()
    {
        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var grpcClient = new JobGrpcService.JobGrpcServiceClient(channel);
        var headers = new Metadata { { "authorization", $"Bearer {Token(host.Rsa)}" } };
        var created = await grpcClient.CreateRoleExportAsync(
            new Contracts.Protos.Jobs.RoleExportParams { Format = "csv" }, headers);

        var socketClient = host.Host.Server.CreateWebSocketClient();
        using var socket = await socketClient.ConnectAsync(new Uri("ws://localhost/ws/exports"), default);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await SendSocketJsonAsync(socket, new { type = "authenticate", accessToken = Token(host.Rsa) }, deadline.Token);
        using var ready = await ReceiveSocketJsonAsync(socket, deadline.Token);
        Assert.Equal("ready", ready.RootElement.GetProperty("type").GetString());

        const string missingId = "999999999";
        await SendSocketJsonAsync(socket, new
        {
            type = "watch",
            jobIds = new[] { created.Id, missingId }
        }, deadline.Token);

        using var state = await ReceiveSocketJsonAsync(socket, deadline.Token);
        Assert.Equal("export-job-changed", state.RootElement.GetProperty("type").GetString());
        Assert.Equal(created.Id, state.RootElement.GetProperty("jobId").GetString());
        Assert.Equal("Pending", state.RootElement.GetProperty("status").GetString());
        Assert.Equal("roles", state.RootElement.GetProperty("resourceType").GetString());
        Assert.Equal("csv", state.RootElement.GetProperty("format").GetString());

        using var missing = await ReceiveSocketJsonAsync(socket, deadline.Token);
        Assert.Equal("export-job-missing", missing.RootElement.GetProperty("type").GetString());
        Assert.Equal(missingId, missing.RootElement.GetProperty("jobId").GetString());
    }

    [Theory]
    [InlineData("/api/roles/export/jobs", false, "roles:1", HttpStatusCode.Unauthorized)]
    [InlineData("/api/roles/export/jobs", true, "users:1", HttpStatusCode.Forbidden)]
    [InlineData("/api/users/export/jobs", false, "users:1", HttpStatusCode.Unauthorized)]
    [InlineData("/api/users/export/jobs", true, "roles:1", HttpStatusCode.Forbidden)]
    [InlineData("/api/posts/export/jobs", false, "posts:1", HttpStatusCode.Unauthorized)]
    [InlineData("/api/posts/export/jobs", true, "users:1", HttpStatusCode.Forbidden)]
    [InlineData("/api/admin/comments/export/jobs", false, "comments:1", HttpStatusCode.Unauthorized)]
    [InlineData("/api/admin/comments/export/jobs", true, "users:1", HttpStatusCode.Forbidden)]
    [InlineData("/api/posts/categories/export/jobs", false, "categories:1", HttpStatusCode.Unauthorized)]
    [InlineData("/api/posts/categories/export/jobs", true, "users:1", HttpStatusCode.Forbidden)]
    [InlineData("/api/posts/series/export/jobs", false, "series:1", HttpStatusCode.Unauthorized)]
    [InlineData("/api/posts/series/export/jobs", true, "users:1", HttpStatusCode.Forbidden)]
    [InlineData("/api/posts/tags/export/jobs", false, "tags:1", HttpStatusCode.Unauthorized)]
    [InlineData("/api/posts/tags/export/jobs", true, "users:1", HttpStatusCode.Forbidden)]
    [InlineData("/api/admin/short-links/export/jobs", false, "short_links:1", HttpStatusCode.Unauthorized)]
    [InlineData("/api/admin/short-links/export/jobs", true, "posts:1", HttpStatusCode.Forbidden)]
    public async Task Rejects_unauthorized_export_without_creating_job(
        string path, bool authenticated, string permission, HttpStatusCode expected)
    {
        var client = host.GatewayClient;
        if (authenticated) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(host.Rsa, permission: permission));
        using var response = await client.PostAsJsonAsync(path, new { format = "csv" });
        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(await GetJobsAsync());
    }

    [Theory]
    [InlineData("posts", "post.PostExportGrpcService", "StreamPosts")]
    [InlineData("comments", "post.CommentExportGrpcService", "StreamComments")]
    [InlineData("categories", "post.CategoryExportGrpcService", "StreamCategories")]
    [InlineData("series", "post.SeriesExportGrpcService", "StreamSeries")]
    [InlineData("tags", "post.TagExportGrpcService", "StreamTags")]
    [InlineData("short_links", "post.ShortLinkExportGrpcService", "StreamShortLinks")]
    public async Task Creates_content_export_job_with_the_post_source(
        string resourceType,
        string serviceName,
        string methodName)
    {
        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new JobGrpcService.JobGrpcServiceClient(channel);
        var headers = new Metadata { { "authorization", $"Bearer {Token(host.Rsa, permission: $"{resourceType}:1")}" } };

        JobRecord created = resourceType switch
        {
            "posts" => await client.CreatePostExportAsync(new Contracts.Protos.Jobs.PostExportParams
            {
                Search = "markdown",
                IsFeatured = false,
                Format = "xlsx"
            }, headers),
            "comments" => await client.CreateCommentExportAsync(new CommentExportParams
            {
                Search = "feedback",
                Status = "approved",
                PostId = 42,
                Format = "xlsx"
            }, headers),
            "categories" => await client.CreateCategoryExportAsync(new CategoryExportParams
            {
                Search = "backend",
                IsActive = false,
                Format = "xlsx"
            }, headers),
            "series" => await client.CreateSeriesExportAsync(new SeriesExportParams
            {
                Search = "services",
                IsActive = false,
                Format = "xlsx"
            }, headers),
            "tags" => await client.CreateTagExportAsync(new TagExportParams
            {
                Search = "dotnet",
                IsActive = false,
                Format = "xlsx"
            }, headers),
            "short_links" => await client.CreateShortLinkExportAsync(new ShortLinkExportParams
            {
                Search = "tet",
                Status = "expired",
                TargetType = "url",
                Origin = "admin",
                HasPassword = false,
                Format = "xlsx"
            }, headers),
            _ => throw new InvalidOperationException()
        };

        var job = await GetJobAsync(long.Parse(created.Id));
        var exportRequest = ExportJobSerializer.Parse(job);
        Assert.Equal(resourceType, exportRequest.ResourceType);
        Assert.Equal("xlsx", exportRequest.Format);
        Assert.Equal("http://localhost:5002", exportRequest.SourceUrl);
        Assert.Equal(serviceName, exportRequest.ServiceName);
        Assert.Equal(methodName, exportRequest.MethodName);
        if (resourceType == "comments")
        {
            var sourceRequest = Contracts.Protos.Post.AdminCommentParams.Parser.ParseJson(
                exportRequest.RequestJson);
            Assert.Equal("feedback", sourceRequest.Search);
            Assert.Equal("approved", sourceRequest.Status);
            Assert.Equal(42, sourceRequest.PostId);
        }
        if (resourceType == "short_links")
            Assert.Equal(new Contracts.Protos.Post.ShortLinkParams
            {
                Search = "tet", Status = "expired", TargetType = "url", Origin = "admin", HasPassword = false
            }, Contracts.Protos.Post.ShortLinkParams.Parser.ParseJson(exportRequest.RequestJson));
    }

    [Fact]
    public async Task Refuses_unknown_short_link_filters()
    {
        using var channel = GrpcChannel.ForAddress("http://localhost",
            new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new JobGrpcService.JobGrpcServiceClient(channel);
        var headers = new Metadata { { "authorization", $"Bearer {Token(host.Rsa, permission: "short_links:1")}" } };

        foreach (var filter in new ShortLinkExportParams[] { new() { Status = "x" }, new() { TargetType = "x" }, new() { Origin = "x" } })
            Assert.Equal(400, (await client.CreateShortLinkExportAsync(filter, headers)).Result.StatusCode);
        Assert.Empty(await GetJobsAsync());
    }

    [Fact]
    public async Task Validates_filters_and_restricts_status_and_files_to_owner()
    {
        using var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() });
        var client = new JobGrpcService.JobGrpcServiceClient(channel);
        var headers = new Metadata { { "authorization", $"Bearer {Token(host.Rsa)}" } };
        var unsupported = await client.CreateRoleExportAsync(
            new Contracts.Protos.Jobs.RoleExportParams { Format = "pdf" }, headers);
        Assert.False(unsupported.Result.Success);
        Assert.Equal(400, unsupported.Result.StatusCode);
        var invalidDates = await client.CreateRoleExportAsync(
            new Contracts.Protos.Jobs.RoleExportParams
            {
                CreatedAtFrom = Timestamp.FromDateTime(DateTime.UtcNow),
                CreatedAtTo = Timestamp.FromDateTime(DateTime.UtcNow.AddDays(-1))
            }, headers);
        Assert.False(invalidDates.Result.Success);
        Assert.Equal(400, invalidDates.Result.StatusCode);
        var created = await client.CreateRoleExportAsync(new Contracts.Protos.Jobs.RoleExportParams { IsActive = false }, headers);
        var request = new JobLookup { Id = created.Id };
        using var pending = client.DownloadJob(request, headers);
        Assert.True(await pending.ResponseStream.MoveNext(default));
        Assert.False(pending.ResponseStream.Current.Result.Success);
        Assert.Equal(400, pending.ResponseStream.Current.Result.StatusCode);
        var otherHeaders = new Metadata { { "authorization", $"Bearer {Token(host.Rsa, userId: 99)}" } };
        var otherStatus = await client.GetJobAsync(request, otherHeaders);
        using var otherFile = client.DownloadJob(request, otherHeaders);
        Assert.True(await otherFile.ResponseStream.MoveNext(default));
        Assert.False(otherStatus.Result.Success);
        Assert.Equal(404, otherStatus.Result.StatusCode);
        Assert.False(otherFile.ResponseStream.Current.Result.Success);
        Assert.Equal(404, otherFile.ResponseStream.Current.Result.StatusCode);
    }

    [Fact]
    public async Task Worker_failure_returns_error_and_never_publishes_partial_file()
    {
        host.Source.Configure(fail: true);
        await host.StartWorkerAsync();
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(host.Rsa));
        using var response = await client.PostAsJsonAsync("/api/roles/export", new { format = "csv" });
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var job = await GetSingleJobAsync();
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Null(job.ResultJson);
        Assert.DoesNotContain("source-secret-error", await response.Content.ReadAsStringAsync());
        Assert.True(!Directory.Exists(host.StoragePath) ||
            Directory.GetFiles(host.StoragePath).Length == 0);
    }

    [Fact]
    public async Task Client_disconnect_does_not_cancel_background_job()
    {
        host.Source.Configure(delay: TimeSpan.FromMilliseconds(200));
        await host.StartWorkerAsync();
        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(host.Rsa));
        using var cancellation = new CancellationTokenSource();
        var request = client.PostAsJsonAsync("/api/roles/export", new { format = "csv" }, cancellation.Token);
        await host.Source.Started.WaitAsync(TimeSpan.FromSeconds(10));
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            if ((await GetSingleJobAsync(deadline.Token)).Status == JobStatus.Completed) break;
            await Task.Delay(50, deadline.Token);
        }
    }

    [Fact]
    public async Task Graceful_shutdown_requeues_attempt_and_removes_partial_file()
    {
        var pending = await AddJobAsync();
        var claimed = (await UseQueueAsync(queue => queue.TryClaimAsync(pending.Id, pending.JobType, default)))!;
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();
        using var scope = host.Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ExportJobProcessor>().ProcessAsync(claimed, stopping.Token);
        Assert.Equal(JobStatus.Pending, (await GetJobAsync(claimed.Id)).Status);
        Assert.True(!Directory.Exists(host.StoragePath) ||
            Directory.GetFiles(host.StoragePath).Length == 0);
    }

    private async Task<JobEntity> AddJobAsync(JobEntity? job = null)
    {
        job ??= new JobEntity { JobType = JobType.Export, RequestedBy = 42 };
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        db.Jobs.Add(job);
        await db.SaveChangesAsync();
        return job;
    }

    private async Task<JobEntity> GetJobAsync(long id, CancellationToken cancellationToken = default)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        return await db.Jobs.SingleAsync(job => job.Id == id, cancellationToken);
    }

    private async Task<JobEntity> GetSingleJobAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        return await db.Jobs.SingleAsync(cancellationToken);
    }

    private async Task<List<JobEntity>> GetJobsAsync()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        return await db.Jobs.ToListAsync();
    }

    private async Task<TResult> UseQueueAsync<TResult>(Func<IJobQueue, Task<TResult>> action)
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
        return await action(queue);
    }

    private static string Token(RSA rsa, long userId = 42, string permission = "roles:1") =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "app-auth", "app-services", [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim("perm", permission)],
            expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256)));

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
            Assert.Equal(WebSocketMessageType.Text, result.MessageType);
            content.Write(buffer, 0, result.Count);
            if (result.EndOfMessage) return JsonDocument.Parse(content.ToArray());
        }
    }

}
