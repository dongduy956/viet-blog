using System.IdentityModel.Tokens.Jwt;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Jobs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

[Collection("job_api")]
public sealed class ImportFlowTests(host_job host) : IAsyncLifetime
{
    public Task InitializeAsync() => host.ResetAsync();

    public Task DisposeAsync() => host.StopWorkerAsync();

    [Fact]
    public async Task Upload_is_owner_scoped_streamed_hashed_and_immutable_after_seal()
    {
        var content = Encoding.UTF8.GetBytes("code,name\r\neditor,Editor\r\n");
        var uploadId = await CreateUploadAsync(content.Length);

        SetToken(userId: 99);
        using (var forbidden = await PutUploadAsync(uploadId, content))
            Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);

        SetToken();
        using (var uploaded = await PutUploadAsync(uploadId, content))
            Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        using (var sealedResponse = await host.Client.PostAsync($"/api/imports/uploads/{uploadId}/seal", null))
            Assert.Equal(HttpStatusCode.OK, sealedResponse.StatusCode);
        using (var immutable = await PutUploadAsync(uploadId, content))
            Assert.Equal(HttpStatusCode.Conflict, immutable.StatusCode);

        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        var upload = await db.ImportUploads.AsNoTracking().SingleAsync(item => item.Id == uploadId);
        Assert.Equal(42, upload.RequestedBy);
        Assert.Equal(content.Length, upload.UploadedSize);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(content)), upload.Sha256);
        Assert.Equal(ImportUploadStatus.Sealed, upload.Status);
        Assert.NotNull(upload.FileKey);
        Assert.True(scope.ServiceProvider.GetRequiredService<IImportFileStore>().Exists(upload.FileKey!));
    }

    [Fact]
    public async Task Upload_rejects_a_chunk_that_exceeds_the_declared_size()
    {
        var uploadId = await CreateUploadAsync(5);

        using var response = await PutUploadAsync(uploadId, Encoding.UTF8.GetBytes("too long"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var upload = await scope.ServiceProvider.GetRequiredService<JobsDbContext>()
            .ImportUploads.AsNoTracking().SingleAsync(item => item.Id == uploadId);
        Assert.Equal(ImportUploadStatus.Created, upload.Status);
        Assert.False(scope.ServiceProvider.GetRequiredService<IImportFileStore>().Exists(upload.PartialFileKey));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("9223372036854775808")]
    public async Task Upload_rejects_missing_or_invalid_offsets(string? offset)
    {
        var uploadId = await CreateUploadAsync(4);
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/imports/uploads/{uploadId}")
        {
            Content = new ByteArrayContent([1])
        };
        if (offset != null) request.Headers.TryAddWithoutValidation("Upload-Offset", offset);

        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Upload_rejects_multiple_offsets()
    {
        var uploadId = await CreateUploadAsync(4);
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/imports/uploads/{uploadId}")
        {
            Content = new ByteArrayContent([1])
        };
        request.Headers.TryAddWithoutValidation("Upload-Offset", ["0", "1"]);

        using var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Concurrent_uploads_return_success_and_conflict_without_server_error()
    {
        var content = new byte[1024 * 1024];
        var uploadId = await CreateUploadAsync(content.Length);
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = PutUploadAsync(uploadId, new DelayedHttpContent(content, firstStarted));
        await firstStarted.Task;
        await Task.Delay(100);
        var second = PutUploadAsync(uploadId, new ByteArrayContent(content));

        var responses = await Task.WhenAll(first, second);

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.DoesNotContain(responses, response => response.StatusCode == HttpStatusCode.InternalServerError);
        foreach (var response in responses) response.Dispose();
    }

    [Fact]
    public async Task Upload_resumes_from_the_persisted_offset_after_an_interruption()
    {
        var content = Encoding.UTF8.GetBytes("code,name\r\neditor,Editor\r\n");
        const int persistedBytes = 9;
        var uploadId = await CreateUploadAsync(content.Length);

        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
            var upload = await db.ImportUploads.AsNoTracking().SingleAsync(item => item.Id == uploadId);
            var files = scope.ServiceProvider.GetRequiredService<IImportFileStore>();
            await using var partial = files.OpenWrite(upload.PartialFileKey);
            await partial.WriteAsync(content.AsMemory(0, persistedBytes));
            await partial.FlushAsync();
        }

        using (var progressResponse = await host.Client.GetAsync($"/api/imports/uploads/{uploadId}"))
        {
            Assert.Equal(HttpStatusCode.OK, progressResponse.StatusCode);
            using var progress = JsonDocument.Parse(await progressResponse.Content.ReadAsStringAsync());
            Assert.Equal(
                persistedBytes,
                progress.RootElement.GetProperty("data").GetProperty("uploadedSize").GetInt64());
        }
        using (var wrongOffset = await PutUploadAsync(uploadId, content[persistedBytes..], offset: 0))
            Assert.Equal(HttpStatusCode.Conflict, wrongOffset.StatusCode);
        using (var resumed = await PutUploadAsync(
            uploadId,
            content[persistedBytes..],
            offset: persistedBytes))
        {
            Assert.Equal(HttpStatusCode.OK, resumed.StatusCode);
            using var progress = JsonDocument.Parse(await resumed.Content.ReadAsStringAsync());
            Assert.Equal(
                content.Length,
                progress.RootElement.GetProperty("data").GetProperty("uploadedSize").GetInt64());
        }
        using (var sealedResponse = await host.Client.PostAsync($"/api/imports/uploads/{uploadId}/seal", null))
            Assert.Equal(HttpStatusCode.OK, sealedResponse.StatusCode);

        await using var verification = host.Host.Services.CreateAsyncScope();
        var stored = await verification.ServiceProvider.GetRequiredService<JobsDbContext>()
            .ImportUploads.AsNoTracking().SingleAsync(item => item.Id == uploadId);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(content)), stored.Sha256);
        Assert.Equal(ImportUploadStatus.Sealed, stored.Status);
    }

    [Fact]
    public async Task Upload_recovers_when_the_file_was_finalized_before_the_database_update()
    {
        var content = Encoding.UTF8.GetBytes("code,name\r\neditor,Editor\r\n");
        var uploadId = await CreateUploadAsync(content.Length);

        await using (var scope = host.Host.Services.CreateAsyncScope())
        {
            var files = scope.ServiceProvider.GetRequiredService<IImportFileStore>();
            await using var finalized = files.Create($"{uploadId}.csv");
            await finalized.WriteAsync(content);
            await finalized.FlushAsync();
        }

        using (var progressResponse = await host.Client.GetAsync($"/api/imports/uploads/{uploadId}"))
        {
            Assert.Equal(HttpStatusCode.OK, progressResponse.StatusCode);
            using var progress = JsonDocument.Parse(await progressResponse.Content.ReadAsStringAsync());
            Assert.Equal(
                content.Length,
                progress.RootElement.GetProperty("data").GetProperty("uploadedSize").GetInt64());
            Assert.Equal(
                nameof(ImportUploadStatus.Uploaded),
                progress.RootElement.GetProperty("data").GetProperty("status").GetString());
        }
        using (var sealedResponse = await host.Client.PostAsync($"/api/imports/uploads/{uploadId}/seal", null))
            Assert.Equal(HttpStatusCode.OK, sealedResponse.StatusCode);

        await using var verification = host.Host.Services.CreateAsyncScope();
        var stored = await verification.ServiceProvider.GetRequiredService<JobsDbContext>()
            .ImportUploads.AsNoTracking().SingleAsync(item => item.Id == uploadId);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(content)), stored.Sha256);
        Assert.Equal(ImportUploadStatus.Sealed, stored.Status);
    }

    [Theory]
    [InlineData("csv")]
    [InlineData("xlsx")]
    public async Task Downloaded_import_template_contains_three_sample_rows(string format)
    {
        SetToken();
        using var response = await host.Client.GetAsync($"/api/imports/templates/roles?format={format}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var content = await response.Content.ReadAsStreamAsync();
        await using var reader = await ImportTabularReader.OpenAsync(content, format);
        var rows = new List<ImportRawRow>();
        await foreach (var row in reader.ReadRowsAsync()) rows.Add(row);

        Assert.Equal(3, rows.Count);
        Assert.All(rows, row => Assert.Empty(ImportRowParser.Parse("roles", row).Issues));
    }

    [Fact]
    public async Task Concurrent_job_creation_returns_the_same_job()
    {
        var content = Encoding.UTF8.GetBytes("code,name\r\neditor,Editor\r\n");
        var uploadId = await CreateUploadAsync(content.Length);
        using (var upload = await PutUploadAsync(uploadId, content))
            Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        using (var seal = await host.Client.PostAsync($"/api/imports/uploads/{uploadId}/seal", null))
            Assert.Equal(HttpStatusCode.OK, seal.StatusCode);

        var responses = await Task.WhenAll(
            host.Client.PostAsJsonAsync("/api/imports/jobs", new { uploadId = uploadId.ToString() }),
            host.Client.PostAsJsonAsync("/api/imports/jobs", new { uploadId = uploadId.ToString() }));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var jobIds = new List<string>();
        foreach (var response in responses)
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            jobIds.Add(body.RootElement.GetProperty("data").GetProperty("id").GetString()!);
        }
        Assert.Single(jobIds.Distinct());
        foreach (var response in responses) response.Dispose();
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        Assert.Equal(1, await db.Jobs.CountAsync(job => job.JobType == JobType.Import));
        Assert.NotNull((await db.ImportUploads.AsNoTracking().SingleAsync(item => item.Id == uploadId)).JobId);
    }

    [Fact]
    public async Task Job_creation_retry_returns_the_existing_job()
    {
        var content = Encoding.UTF8.GetBytes("code,name\r\neditor,Editor\r\n");
        var uploadId = await CreateUploadAsync(content.Length);
        using (var upload = await PutUploadAsync(uploadId, content))
            Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        using (var seal = await host.Client.PostAsync($"/api/imports/uploads/{uploadId}/seal", null))
            Assert.Equal(HttpStatusCode.OK, seal.StatusCode);

        using var first = await host.Client.PostAsJsonAsync(
            "/api/imports/jobs",
            new { uploadId = uploadId.ToString() });
        using var retry = await host.Client.PostAsJsonAsync(
            "/api/imports/jobs",
            new { uploadId = uploadId.ToString() });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        using var firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        using var retryBody = JsonDocument.Parse(await retry.Content.ReadAsStringAsync());
        Assert.Equal(
            firstBody.RootElement.GetProperty("data").GetProperty("id").GetString(),
            retryBody.RootElement.GetProperty("data").GetProperty("id").GetString());
    }

    [Fact]
    public void Upload_model_preserves_ids_above_javascript_safe_integer()
    {
        var model = ImportUploadModel.FromEntity(new ImportUploadEntity
        {
            Id = 9_007_199_254_740_993,
            ResourceType = "roles",
            Format = "csv",
            OriginalFileName = "roles.csv",
            ContentType = "text/csv"
        });

        Assert.Equal("9007199254740993", model.Id);
    }

    [Fact]
    public async Task Error_part_writer_replaces_a_stale_partial_file_atomically()
    {
        const long jobId = 912345;
        const int batchIndex = 0;
        await using var scope = host.Host.Services.CreateAsyncScope();
        var files = scope.ServiceProvider.GetRequiredService<IImportFileStore>();
        await using (var stale = files.Create($"{jobId}-{batchIndex}.import-errors.part.partial"))
            await stale.WriteAsync(Encoding.UTF8.GetBytes("stale"));

        await scope.ServiceProvider.GetRequiredService<ImportErrorReportWriter>().WriteBatchAsync(
            jobId,
            batchIndex,
            [new ImportRowIssue(2, "required", "name", "name is required.")],
            default);

        Assert.True(files.Exists($"{jobId}-{batchIndex}.import-errors.part"));
        Assert.False(files.Exists($"{jobId}-{batchIndex}.import-errors.part.partial"));
        await using var content = files.OpenRead($"{jobId}-{batchIndex}.import-errors.part");
        using var reader = new StreamReader(content, Encoding.UTF8);
        Assert.Equal("2,required,name,name is required.", (await reader.ReadToEndAsync()).Trim());
    }

    [Fact]
    public async Task Import_completes_valid_rows_and_publishes_an_error_report()
    {
        var jobId = await CreateJobAsync(
            "code,name,description,is_active\r\neditor,Editor,,true\r\nauthor,,,true\r\n");
        await host.StartWorkerAsync();

        var job = await WaitForTerminalAsync(jobId);
        var checkpoint = ImportCheckpoint.Restore(job);

        Assert.Equal(JobStatus.Completed, job.Status);
        Assert.Equal(2, checkpoint.RowsRead);
        Assert.Equal(1, checkpoint.Created);
        Assert.Equal(1, checkpoint.Failed);
        var call = Assert.Single(host.ImportWriter.Calls);
        Assert.Equal(ImportMode.Continue, call.Mode);
        Assert.IsType<RoleImportDataRow>(Assert.Single(call.Rows));
        Assert.NotNull(job.FileKey);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var files = scope.ServiceProvider.GetRequiredService<IImportFileStore>();
        await using var report = files.OpenRead(job.FileKey!);
        using var reader = new StreamReader(report, Encoding.UTF8);
        Assert.Contains("required,name", await reader.ReadToEndAsync());
    }

    private async Task<long> CreateUploadAsync(long size)
    {
        SetToken();
        using var response = await host.Client.PostAsJsonAsync("/api/imports/uploads", new
        {
            resourceType = "roles",
            fileName = "roles.csv",
            contentType = "text/csv",
            fileSize = size
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return long.Parse(
            body.RootElement.GetProperty("data").GetProperty("id").GetString()!,
            CultureInfo.InvariantCulture);
    }

    private async Task<long> CreateJobAsync(string csv)
    {
        var content = Encoding.UTF8.GetBytes(csv);
        var uploadId = await CreateUploadAsync(content.Length);
        using (var upload = await PutUploadAsync(uploadId, content))
            Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        using (var seal = await host.Client.PostAsync($"/api/imports/uploads/{uploadId}/seal", null))
            Assert.Equal(HttpStatusCode.OK, seal.StatusCode);
        using var response = await host.Client.PostAsJsonAsync(
            "/api/imports/jobs",
            new { uploadId = uploadId.ToString(CultureInfo.InvariantCulture) });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return long.Parse(body.RootElement.GetProperty("data").GetProperty("id").GetString()!);
    }

    private async Task<HttpResponseMessage> PutUploadAsync(long uploadId, byte[] content, long offset = 0)
        => await PutUploadAsync(uploadId, new ByteArrayContent(content), offset);

    private async Task<HttpResponseMessage> PutUploadAsync(
        long uploadId,
        HttpContent content,
        long offset = 0)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/imports/uploads/{uploadId}")
        {
            Content = content
        };
        request.Headers.Add("Upload-Offset", offset.ToString(CultureInfo.InvariantCulture));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return await host.Client.SendAsync(request);
    }

    private sealed class DelayedHttpContent(byte[] content, TaskCompletionSource started) : HttpContent
    {
        protected override bool TryComputeLength(out long length)
        {
            length = content.Length;
            return true;
        }

        protected override async Task SerializeToStreamAsync(
            Stream stream,
            TransportContext? context)
        {
            started.TrySetResult();
            await Task.Delay(500);
            await stream.WriteAsync(content);
        }
    }

    private async Task<JobEntity> WaitForTerminalAsync(long jobId)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (true)
        {
            await using var scope = host.Host.Services.CreateAsyncScope();
            var job = await scope.ServiceProvider.GetRequiredService<JobsDbContext>()
                .Jobs.AsNoTracking().SingleAsync(item => item.Id == jobId, deadline.Token);
            if (job.Status is JobStatus.Completed or JobStatus.Failed) return job;
            await Task.Delay(50, deadline.Token);
        }
    }

    private void SetToken(long userId = 42) =>
        host.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
                "app-auth",
                "app-services",
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim("perm", "roles:7")],
                expires: DateTime.UtcNow.AddMinutes(10),
                signingCredentials: new SigningCredentials(
                    new RsaSecurityKey(host.Rsa),
                    SecurityAlgorithms.RsaSha256))));
}
