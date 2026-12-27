extern alias MediaGrpc;

using Media.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tests;

[CollectionDefinition("media_api")]
public class host_media_collection : ICollectionFixture<host_media> { }

public class host_media : IDisposable
{
    public readonly WebApplicationFactory<MediaGrpc::Program> Host;
    public HttpClient Client { get; }
    public string StoragePath => storagePath;

    private static readonly string DbName = $"media_test_{Guid.NewGuid():N}";
    private readonly string storagePath = Path.Combine(Path.GetTempPath(), $"app_media_test_{Guid.NewGuid():N}");
    private static string ConnectionString =>
        $"Host=postgres.internal;Port=5432;Database={DbName};Username=postgres;Password=postgres";

    public host_media()
    {
        MediaWeb? host = null;
        try
        {
            var options = new DbContextOptionsBuilder<MediaDbContext>()
                .UseNpgsql(ConnectionString)
                .Options;
            using (var database = new MediaDbContext(options))
                database.Database.EnsureCreated();

            host = new MediaWeb(DbName, storagePath);
            var client = host.CreateClient();
            Host = host;
            Client = client;
        }
        catch
        {
            try
            {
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
                    if (Directory.Exists(storagePath))
                        Directory.Delete(storagePath, recursive: true);
                }
            }
            throw;
        }
    }

    public void Dispose()
    {
        try
        {
            Client.Dispose();
            Host.DisposeAsync().GetAwaiter().GetResult();
        }
        finally
        {
            try
            {
                TestPostgresDatabase.Drop(DbName);
            }
            finally
            {
                if (Directory.Exists(storagePath))
                    Directory.Delete(storagePath, recursive: true);
            }
        }
    }
}

internal class MediaWeb(string dbName, string storagePath) : WebApplicationFactory<MediaGrpc::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            "ConnectionStrings:MediaDb",
            $"Host=postgres.internal;Port=5432;Database={dbName};Username=postgres;Password=postgres");
        builder.UseSetting("Storage:LocalPath", storagePath);
        builder.UseSetting("Storage:BaseUrl", "/uploads");
        builder.UseSetting("Worker", "false");
        builder.UseSetting("Jwt:PublicKey", TestSecurityConfiguration.JwtPublicKey);
        builder.UseSetting(
            "MediaUploadAuthorization:ServiceKey",
            TestSecurityConfiguration.MediaUploadServiceKey);
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.ConfigureServices(services =>
        {
            services.AddHostedService<InitStartUp>();
        });

        base.ConfigureWebHost(builder);
    }

    public class InitStartUp(IServiceProvider provider) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            await using var scope = provider.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
            await database.Database.EnsureCreatedAsync(cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
