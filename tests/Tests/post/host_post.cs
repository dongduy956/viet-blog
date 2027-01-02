extern alias PostGrpc;
using Contracts.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Post.Infrastructure.Persistence;
using Post.Infrastructure.Sinks;

namespace Tests;

[CollectionDefinition("post_api")]
public class host_post_collection : ICollectionFixture<host_post> { }

public class host_post : IDisposable
{
    public readonly WebApplicationFactory<PostGrpc::Program> Host;
    public HttpClient Client { get; }

    private static readonly string DbName = $"post_test_{Guid.NewGuid():N}";
    private static readonly string PostIndexName = $"posts-test-{Guid.NewGuid():N}";
    private static readonly string CategoryIndexName = $"categories-test-{Guid.NewGuid():N}";
    private static readonly string SeriesIndexName = $"series-test-{Guid.NewGuid():N}";
    private static readonly string TagIndexName = $"tags-test-{Guid.NewGuid():N}";

    public host_post()
    {
        PostWeb? host = null;
        try
        {
            host = new PostWeb(
                DbName,
                PostIndexName,
                CategoryIndexName,
                SeriesIndexName,
                TagIndexName);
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

internal class PostWeb : WebApplicationFactory<PostGrpc::Program>
{
    private readonly string _dbName;
    private readonly string postIndexName;
    private readonly string categoryIndexName;
    private readonly string seriesIndexName;
    private readonly string tagIndexName;
    private bool isStarted;

    public PostWeb(
        string dbName,
        string postIndexName,
        string categoryIndexName,
        string seriesIndexName,
        string tagIndexName)
    {
        _dbName = dbName;
        this.postIndexName = postIndexName;
        this.categoryIndexName = categoryIndexName;
        this.seriesIndexName = seriesIndexName;
        this.tagIndexName = tagIndexName;
    }

    internal void MarkStarted() => isStarted = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            "ConnectionStrings:PostDb",
            $"Host=postgres.internal;Port=5432;Database={_dbName};Username=postgres;Password=postgres"
        );
        builder.UseSetting("App:UseRedisCache", "redis.internal:6379");
        builder.UseSetting("Worker", "false");
        builder.UseSetting("Jwt:PublicKey", TestSecurityConfiguration.JwtPublicKey);
        builder.UseSetting("Exports:ServiceKey", TestSecurityConfiguration.ExportServiceKey);
        builder.UseSetting("PostSearch:ElasticSearch", "http://els.internal:9200");
        builder.UseSetting("PostSearch:Index", postIndexName);
        builder.UseSetting("CategorySearch:Index", categoryIndexName);
        builder.UseSetting("SeriesSearch:Index", seriesIndexName);
        builder.UseSetting("TagSearch:Index", tagIndexName);
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.ConfigureServices(services =>
        {
            services.AddHostedService<InitStartUp>();
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IExportRelationResolver>();
            services.AddSingleton<IExportRelationResolver, TestExportRelationResolver>();
            services.RemoveAll<ISiteSettingsReader>();
            services.AddSingleton<ISiteSettingsReader, TestSiteSettings>();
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
                var postSearchService = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
                var categorySearchService = scope.ServiceProvider.GetRequiredService<ICategorySearchService>();
                var seriesSearchService = scope.ServiceProvider.GetRequiredService<ISeriesSearchService>();
                var tagSearchService = scope.ServiceProvider.GetRequiredService<ITagSearchService>();

                await Task.WhenAll(
                    postSearchService.EnsureDeletedAsync(),
                    categorySearchService.EnsureDeletedAsync(),
                    seriesSearchService.EnsureDeletedAsync(),
                    tagSearchService.EnsureDeletedAsync());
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
            var postgreSqlContext = scope.ServiceProvider.GetRequiredService<PostDbContext>();
            var postSearchService = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
            var categorySearchService = scope.ServiceProvider.GetRequiredService<ICategorySearchService>();
            var seriesSearchService = scope.ServiceProvider.GetRequiredService<ISeriesSearchService>();
            var tagSearchService = scope.ServiceProvider.GetRequiredService<ITagSearchService>();

            await postgreSqlContext.Database.EnsureCreatedAsync(cancellationToken);
            await Task.WhenAll(
                postSearchService.EnsureCreatedAsync(cancellationToken),
                categorySearchService.EnsureCreatedAsync(cancellationToken),
                seriesSearchService.EnsureCreatedAsync(cancellationToken),
                tagSearchService.EnsureCreatedAsync(cancellationToken));
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            await using var scope = provider.CreateAsyncScope();
            await Task.WhenAll(
                scope.ServiceProvider.GetRequiredService<IPostSearchService>().EnsureDeletedAsync(cancellationToken),
                scope.ServiceProvider.GetRequiredService<ICategorySearchService>().EnsureDeletedAsync(cancellationToken),
                scope.ServiceProvider.GetRequiredService<ISeriesSearchService>().EnsureDeletedAsync(cancellationToken),
                scope.ServiceProvider.GetRequiredService<ITagSearchService>().EnsureDeletedAsync(cancellationToken));
        }
    }
}
