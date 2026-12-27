extern alias AuthGrpc;

using Auth.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tests;

[CollectionDefinition("api")]
public class host_auth_collection : ICollectionFixture<host_auth> { }

public class host_auth : IDisposable
{
    public readonly WebApplicationFactory<AuthGrpc::Program> Host;
    public HttpClient Client { get; }

    private static readonly string DbName = $"auth_test_{Guid.NewGuid():N}";
    private static readonly string RoleIndexName = $"roles-test-{Guid.NewGuid():N}";
    private static readonly string UserIndexName = $"users-test-{Guid.NewGuid():N}";
    private static string ConnectionString =>
        $"Host=postgres.internal;Port=5432;Database={DbName};Username=postgres;Password=postgres";


    public host_auth()
    {
        AuthWeb? host = null;
        try
        {
            var options = new DbContextOptionsBuilder<AuthDbContext>()
                .UseNpgsql(ConnectionString)
                .Options;
            using (var db = new AuthDbContext(options))
                db.Database.EnsureCreated();

            host = new AuthWeb(DbName, RoleIndexName, UserIndexName);
            var client = host.CreateClient();
            host.MarkStarted();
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
                TestPostgresDatabase.Drop(DbName);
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
            TestPostgresDatabase.Drop(DbName);
        }
    }
}

internal class AuthWeb : WebApplicationFactory<AuthGrpc::Program>
{
    private readonly string _dbName;
    private readonly string roleIndexName;
    private readonly string userIndexName;
    private bool isStarted;

    public AuthWeb(string dbName, string roleIndexName, string userIndexName)
    {
        _dbName = dbName;
        this.roleIndexName = roleIndexName;
        this.userIndexName = userIndexName;
    }

    internal void MarkStarted() => isStarted = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {

        builder.UseSetting(
            "ConnectionStrings:AuthDb",
            $"Host=postgres.internal;Port=5432;Database={_dbName};Username=postgres;Password=postgres"
        );
        builder.UseSetting("Redis:ConnectionString", "redis.internal:6379");
        builder.UseSetting("Worker", "false");
        builder.UseSetting("Jwt:PrivateKey", TestSecurityConfiguration.JwtPrivateKey);
        builder.UseSetting("Exports:ServiceKey", TestSecurityConfiguration.ExportServiceKey);
        builder.UseSetting(
            "MediaUploadAuthorization:ServiceKey",
            TestSecurityConfiguration.MediaUploadServiceKey);
        builder.UseSetting("RoleSearch:ElasticSearch", "http://els.internal:9200");
        builder.UseSetting("RoleSearch:Index", roleIndexName);
        builder.UseSetting("UserSearch:Index", userIndexName);
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.ConfigureServices(services =>
        {
            services.AddHostedService<InitStartUp>();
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
                var roleSearchService = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();
                var userSearchService = scope.ServiceProvider.GetRequiredService<IUserSearchService>();
                await Task.WhenAll(
                    roleSearchService.EnsureDeletedAsync(),
                    userSearchService.EnsureDeletedAsync());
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
            var postgreSqlContext = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
            var roleSearchService = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();
            var userSearchService = scope.ServiceProvider.GetRequiredService<IUserSearchService>();

            await postgreSqlContext.Database.EnsureCreatedAsync(cancellationToken);
            await roleSearchService.EnsureCreatedAsync(cancellationToken);
            await userSearchService.EnsureCreatedAsync(cancellationToken);
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            await using var scope = provider.CreateAsyncScope();
            var roleSearchService = scope.ServiceProvider.GetRequiredService<IRoleSearchService>();
            var userSearchService = scope.ServiceProvider.GetRequiredService<IUserSearchService>();
            await roleSearchService.EnsureDeletedAsync(cancellationToken);
            await userSearchService.EnsureDeletedAsync(cancellationToken);
        }
    }
}
