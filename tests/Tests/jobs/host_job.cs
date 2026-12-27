extern alias GatewayApi;
extern alias JobsGrpc;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Contracts.Common;
using Contracts.Configurations;
using Gateway.Api;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;
using Jobs.Application.Workers;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Jobs.Infrastructure.Persistence;
using Jobs.Infrastructure.Sinks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Tests;

[CollectionDefinition("job_api")]
public class host_job_collection : ICollectionFixture<host_job> { }

public class host_job : IDisposable
{
    public readonly WebApplicationFactory<JobsGrpc::Program> Host;
    public readonly WebApplicationFactory<GatewayApi::Program> GatewayHost;
    public HttpClient Client { get; }
    public HttpClient GatewayClient { get; }
    public RSA Rsa { get; } = RSA.Create(2048);
    public TestExportReader Source { get; }
    public TestBroadcastPublisher BroadcastPublisher { get; }
    public TestTelegramBroadcastPublisher TelegramBroadcastPublisher { get; }
    public TestImportBatchWriter ImportWriter { get; }
    public string StoragePath => Path.Combine(root, "exports");
    public string ImportStoragePath => Path.Combine(root, "imports");

    private static readonly string DbName = $"jobs_test_{Guid.NewGuid():N}";
    private static readonly string BroadcastJobIndexName =
        $"broadcast-jobs-test-{Guid.NewGuid():N}";
    private readonly string root = Path.Combine(Path.GetTempPath(), $"app-export-tests-{Guid.NewGuid():N}");
    private IServiceScope? workerScope;
    private JobWorker? worker;

    public host_job()
    {
        JobWeb? host = null;
        GatewayWeb? gatewayHost = null;
        HttpClient? client = null;
        HttpClient? gatewayClient = null;
        try
        {
            Directory.CreateDirectory(root);
            host = new JobWeb(DbName, BroadcastJobIndexName, StoragePath, Rsa);
            client = host.CreateClient();
            host.MarkStarted();
            var source = host.Services.GetRequiredService<TestExportReader>();
            var broadcastPublisher = host.Services.GetRequiredService<TestBroadcastPublisher>();
            var telegramBroadcastPublisher = host.Services
                .GetRequiredService<TestTelegramBroadcastPublisher>();
            var importWriter = host.Services.GetRequiredService<TestImportBatchWriter>();
            gatewayHost = new GatewayWeb(host, Rsa);
            gatewayClient = gatewayHost.CreateClient();

            Host = host;
            Client = client;
            Source = source;
            BroadcastPublisher = broadcastPublisher;
            TelegramBroadcastPublisher = telegramBroadcastPublisher;
            ImportWriter = importWriter;
            GatewayHost = gatewayHost;
            GatewayClient = gatewayClient;
        }
        catch
        {
            try
            {
                gatewayClient?.Dispose();
                gatewayHost?.Dispose();
                client?.Dispose();
                host?.Dispose();
            }
            finally
            {
                try
                {
                    TestPostgresDatabase.Drop(DbName);
                }
                finally
                {
                    if (Directory.Exists(root))
                        Directory.Delete(root, recursive: true);
                    Rsa.Dispose();
                }
            }
            throw;
        }
    }

    public async Task ResetAsync()
    {
        await StopWorkerAsync();
        Source.Reset();
        BroadcastPublisher.Reset();
        TelegramBroadcastPublisher.Reset();
        ImportWriter.Reset();
        Client.DefaultRequestHeaders.Clear();
        GatewayClient.DefaultRequestHeaders.Clear();

        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
        await db.ImportUploads.ExecuteDeleteAsync();
        await db.Jobs.ExecuteDeleteAsync();
        var searchService = scope.ServiceProvider
            .GetRequiredService<BroadcastJobSearchService>();
        await searchService.EnsureDeletedAsync();
        await searchService.EnsureCreatedAsync();
        if (Directory.Exists(StoragePath))
            Directory.Delete(StoragePath, recursive: true);
        if (Directory.Exists(ImportStoragePath))
            Directory.Delete(ImportStoragePath, recursive: true);
    }

    public async Task StartWorkerAsync()
    {
        if (worker != null) return;

        var scope = Host.Services.CreateScope();
        var current = scope.ServiceProvider.GetRequiredService<JobWorker>();
        try
        {
            await current.StartAsync(CancellationToken.None);
            workerScope = scope;
            worker = current;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    public async Task StopWorkerAsync()
    {
        var current = worker;
        var scope = workerScope;
        worker = null;
        workerScope = null;
        if (current == null)
        {
            scope?.Dispose();
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await current.StopAsync(timeout.Token);
        }
        finally
        {
            scope?.Dispose();
        }
    }

    public void Dispose()
    {
        try
        {
            GatewayClient.Dispose();
            Client.Dispose();
            try
            {
                StopWorkerAsync().GetAwaiter().GetResult();
            }
            finally
            {
                try
                {
                    GatewayHost.DisposeAsync().GetAwaiter().GetResult();
                }
                finally
                {
                    Host.DisposeAsync().GetAwaiter().GetResult();
                }
            }
        }
        finally
        {
            try
            {
                TestPostgresDatabase.Drop(DbName);
            }
            finally
            {
                if (Path.GetFullPath(root).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) &&
                    Directory.Exists(root))
                    Directory.Delete(root, recursive: true);

                Rsa.Dispose();
            }
        }
    }

    public sealed class TestExportReader : IExportReader
    {
        private TaskCompletionSource started = NewStarted();

        public string ResourceType { get; private set; } = "roles";
        public IReadOnlyList<string> Headers => ["Id", "Name"];
        public bool Fail { get; private set; }
        public TimeSpan Delay { get; private set; }
        public Task Started => started.Task;

        public void Configure(
            string resourceType = "roles",
            bool fail = false,
            TimeSpan? delay = null)
        {
            ResourceType = resourceType;
            Fail = fail;
            Delay = delay ?? TimeSpan.Zero;
            started = NewStarted();
        }

        public void Reset() => Configure();

        public ExportReadResult Read(JobEntity job, CancellationToken cancellationToken)
        {
            var request = ExportJobSerializer.Parse(job);
            if (request.ResourceType != ResourceType)
                throw new InvalidOperationException("Unexpected export resource.");
            return new ExportReadResult(Headers, ReadRows(started, Delay, Fail, cancellationToken));
        }

        private static async IAsyncEnumerable<IReadOnlyList<string?>> ReadRows(
            TaskCompletionSource started,
            TimeSpan delay,
            bool fail,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            started.TrySetResult();
            await Task.Delay(delay, cancellationToken);
            yield return ["1", "Quản trị, \"nội dung\""];
            if (fail) throw new IOException("source-secret-error");
            yield return ["2", "=SUM(1)"];
        }

        private static TaskCompletionSource NewStarted() =>
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public sealed class TestBroadcastPublisher : IBroadcastChannelPublisher
    {
        private readonly ConcurrentQueue<BroadcastMessage> attempts = new();
        private readonly ConcurrentQueue<BroadcastMessage> published = new();
        private readonly HashSet<string> failingAddresses = new(StringComparer.OrdinalIgnoreCase);
        private readonly object sync = new();

        public BroadcastChannel Channel => BroadcastChannel.Email;
        public IReadOnlyList<BroadcastMessage> Attempts => attempts.ToArray();
        public IReadOnlyList<BroadcastMessage> Published => published.ToArray();

        public void FailFor(params string[] addresses)
        {
            lock (sync)
            {
                foreach (var address in addresses) failingAddresses.Add(address);
            }
        }

        public void Reset()
        {
            while (attempts.TryDequeue(out _)) { }
            while (published.TryDequeue(out _)) { }
            lock (sync) failingAddresses.Clear();
        }

        public Task PublishAsync(
            BroadcastMessage message,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attempts.Enqueue(message);
            lock (sync)
            {
                if (failingAddresses.Contains(message.Address))
                    throw new InvalidOperationException("publish-secret-error");
            }

            published.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    public sealed class TestTelegramBroadcastPublisher : IBroadcastChannelPublisher
    {
        private readonly ConcurrentQueue<BroadcastMessage> published = new();

        public BroadcastChannel Channel => BroadcastChannel.Telegram;
        public IReadOnlyList<BroadcastMessage> Published => published.ToArray();

        public void Reset()
        {
            while (published.TryDequeue(out _)) { }
        }

        public Task PublishAsync(
            BroadcastMessage message,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            published.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    public sealed class TestImportBatchWriter : IImportBatchWriter
    {
        private readonly ConcurrentQueue<ImportBatchCall> calls = new();

        public IReadOnlyList<ImportBatchCall> Calls => calls.ToArray();

        public void Reset()
        {
            while (calls.TryDequeue(out _)) { }
        }

        public Task<ImportBatchOutcome> WriteAsync(
            long jobId,
            int batchIndex,
            long requestedBy,
            ImportMode mode,
            string resourceType,
            IReadOnlyList<ImportDataRow> rows,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            calls.Enqueue(new ImportBatchCall(jobId, batchIndex, requestedBy, mode, resourceType, rows));
            return Task.FromResult(new ImportBatchOutcome(rows.Count, 0, 0, 0, []));
        }
    }

    public sealed record ImportBatchCall(
        long JobId,
        int BatchIndex,
        long RequestedBy,
        ImportMode Mode,
        string ResourceType,
        IReadOnlyList<ImportDataRow> Rows);
}

internal class JobWeb : WebApplicationFactory<JobsGrpc::Program>
{
    private readonly string dbName;
    private readonly string broadcastJobIndexName;
    private readonly string storagePath;
    private readonly RSA rsa;
    private bool isStarted;

    public JobWeb(
        string dbName,
        string broadcastJobIndexName,
        string storagePath,
        RSA rsa)
    {
        this.dbName = dbName;
        this.broadcastJobIndexName = broadcastJobIndexName;
        this.storagePath = storagePath;
        this.rsa = rsa;
    }

    internal void MarkStarted() => isStarted = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            "ConnectionStrings:JobsDb",
            $"Host=postgres.internal;Port=5432;Database={dbName};Username=postgres;Password=postgres");
        builder.UseSetting("Jwt:PublicKey", rsa.ExportSubjectPublicKeyInfoPem());
        builder.UseSetting("Exports:ServiceKey", new string('k', 32));
        builder.UseSetting("BroadcastJobSearch:ElasticSearch", "http://els.internal:9200");
        builder.UseSetting("BroadcastJobSearch:Index", broadcastJobIndexName);
        builder.UseSetting("Worker", "false");
        builder.UseSetting("Jobs:CleanupEnabled", "false");
        builder.UseSetting("Jobs:StoragePath", storagePath);
        builder.UseSetting("Jobs:ImportStoragePath", Path.Combine(Path.GetDirectoryName(storagePath)!, "imports"));
        builder.UseSetting("Jobs:PollIntervalSeconds", "1");
        builder.UseSetting("Jobs:HeartbeatSeconds", "1");
        builder.UseSetting("Jobs:LeaseSeconds", "10");
        builder.UseSetting("Logging:LogLevel:Default", "Critical");
        builder.UseSetting("Logging:EventLog:LogLevel:Default", "None");
        builder.ConfigureServices(services =>
        {
            services.AddHostedService<InitStartUp>();
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IExportRelationResolver>();
            services.AddSingleton<IExportRelationResolver, TestExportRelationResolver>();
            services.RemoveAll<IExportReader>();
            services.AddSingleton<host_job.TestExportReader>();
            services.AddSingleton<IExportReader>(provider =>
                provider.GetRequiredService<host_job.TestExportReader>());
            services.RemoveAll<IBroadcastChannelPublisher>();
            services.AddSingleton<host_job.TestBroadcastPublisher>();
            services.AddSingleton<IBroadcastChannelPublisher>(provider =>
                provider.GetRequiredService<host_job.TestBroadcastPublisher>());
            services.AddSingleton<host_job.TestTelegramBroadcastPublisher>();
            services.AddSingleton<IBroadcastChannelPublisher>(provider =>
                provider.GetRequiredService<host_job.TestTelegramBroadcastPublisher>());
            services.RemoveAll<IImportBatchWriter>();
            services.AddSingleton<host_job.TestImportBatchWriter>();
            services.AddSingleton<IImportBatchWriter>(provider =>
                provider.GetRequiredService<host_job.TestImportBatchWriter>());
            services.AddTransient<JobWorker>();
        });

        base.ConfigureWebHost(builder);
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            if (isStarted)
            {
                await using var scope = Services.CreateAsyncScope();
                var searchService = scope.ServiceProvider
                    .GetRequiredService<BroadcastJobSearchService>();
                await searchService.EnsureDeletedAsync();
            }
        }
        finally
        {
            await base.DisposeAsync();
        }
    }

    public class InitStartUp : IHostedService
    {
        private readonly IServiceProvider provider;

        public InitStartUp(IServiceProvider provider)
        {
            this.provider = provider;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<JobsDbContext>();
            var searchService = scope.ServiceProvider
                .GetRequiredService<BroadcastJobSearchService>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
            await searchService.EnsureCreatedAsync(cancellationToken);
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            await using var scope = provider.CreateAsyncScope();
            var searchService = scope.ServiceProvider
                .GetRequiredService<BroadcastJobSearchService>();
            await searchService.EnsureDeletedAsync(cancellationToken);
        }
    }
}

internal class GatewayWeb(
    WebApplicationFactory<JobsGrpc::Program> jobs,
    RSA rsa) : WebApplicationFactory<GatewayApi::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Logging:LogLevel:Default", "Critical");
        builder.UseSetting("Jwt:PublicKey", rsa.ExportSubjectPublicKeyInfoPem());
        builder.UseSetting("Gateway:RateLimit:PermitLimit", int.MaxValue.ToString());
        builder.ConfigureServices(services =>
        {
            services.PostConfigure<JwtOptions>(options =>
                options.PublicKey = rsa.ExportSubjectPublicKeyInfoPem());
            services.AddHttpClient(GrpcDispatcher.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => jobs.Server.CreateHandler());
        });

        base.ConfigureWebHost(builder);
    }
}
