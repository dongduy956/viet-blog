extern alias NotificationGrpc;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using Contracts.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Sinks;

namespace Tests;

[CollectionDefinition("notification_api")]
public class host_notification_collection : ICollectionFixture<host_notification> { }

public class host_notification : IDisposable
{
    public readonly WebApplicationFactory<NotificationGrpc::Program> Host;
    public HttpClient Client { get; }

    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private static readonly string DbName = $"notification_test_{Guid.NewGuid():N}";
    private static readonly string NewsletterSubscriptionIndexName =
        $"newsletter-subscriptions-test-{Guid.NewGuid():N}";
    private static readonly string TelegramSubscriptionIndexName =
        $"telegram-subscriptions-test-{Guid.NewGuid():N}";
    private static string ConnectionString =>
        $"Host=postgres.internal;Port=5432;Database={DbName};Username=postgres;Password=postgres";

    public host_notification()
    {
        NotificationWeb? host = null;
        try
        {
            var options = new DbContextOptionsBuilder<NotificationDbContext>()
                .UseNpgsql(ConnectionString)
                .Options;
            using (var db = new NotificationDbContext(options))
                db.Database.EnsureCreated();

            listener.Start();
            host = new NotificationWeb(
                DbName,
                NewsletterSubscriptionIndexName,
                TelegramSubscriptionIndexName,
                ((IPEndPoint)listener.LocalEndpoint).Port);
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
                try
                {
                    listener.Stop();
                }
                finally
                {
                    TestPostgresDatabase.Drop(DbName);
                }
            }
            throw;
        }
    }

    public T GetRequiredService<T>() where T : notnull => Host.Services.GetRequiredService<T>();

    public Task<TcpClient> AcceptSmtpClientAsync(CancellationToken cancellationToken) =>
        listener.AcceptTcpClientAsync(cancellationToken).AsTask();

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
                listener.Stop();
            }
            finally
            {
                TestPostgresDatabase.Drop(DbName);
            }
        }
    }
}

internal class NotificationWeb : WebApplicationFactory<NotificationGrpc::Program>
{
    private readonly string dbName;
    private readonly string newsletterSubscriptionIndexName;
    private readonly string telegramSubscriptionIndexName;
    private readonly int smtpPort;
    private bool isStarted;

    public NotificationWeb(
        string dbName,
        string newsletterSubscriptionIndexName,
        string telegramSubscriptionIndexName,
        int smtpPort)
    {
        this.dbName = dbName;
        this.newsletterSubscriptionIndexName = newsletterSubscriptionIndexName;
        this.telegramSubscriptionIndexName = telegramSubscriptionIndexName;
        this.smtpPort = smtpPort;
    }

    internal void MarkStarted() => isStarted = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            "ConnectionStrings:NotificationDb",
            $"Host=postgres.internal;Port=5432;Database={dbName};Username=postgres;Password=postgres");
        builder.UseSetting("Worker", "false");
        builder.UseSetting("BroadcastTracking:PublicUrl", "https://blog.test");
        builder.UseSetting("BroadcastTracking:SigningKey", new string('t', 32));
        builder.UseSetting("Jwt:PublicKey", TestSecurityConfiguration.JwtPublicKey);
        builder.UseSetting("Telegram:BotToken", TestSecurityConfiguration.TelegramBotToken);
        builder.UseSetting("Telegram:BotUsername", "AppNotificationBot");
        builder.UseSetting(
            "NewsletterSubscriptionSearch:ElasticSearch",
            "http://els.internal:9200");
        builder.UseSetting(
            "NewsletterSubscriptionSearch:Index",
            $"{newsletterSubscriptionIndexName}-{Guid.NewGuid():N}");
        builder.UseSetting(
            "TelegramSubscriptionSearch:ElasticSearch",
            "http://els.internal:9200");
        builder.UseSetting(
            "TelegramSubscriptionSearch:Index",
            $"{telegramSubscriptionIndexName}-{Guid.NewGuid():N}");
        builder.UseSetting("Exports:ServiceKey", new string('k', 32));
        builder.UseSetting("Smtp:Host", "127.0.0.1");
        builder.UseSetting("Smtp:Port", smtpPort.ToString());
        builder.UseSetting("Smtp:UseSsl", "false");
        builder.UseSetting("Smtp:Username", "");
        builder.UseSetting("Smtp:FromEmail", "no-reply@app.local");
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
                var newsletterSearchService = scope.ServiceProvider
                    .GetRequiredService<INewsletterSubscriptionSearchService>();
                var telegramSearchService = scope.ServiceProvider
                    .GetRequiredService<ITelegramSubscriptionSearchService>();
                await Task.WhenAll(
                    newsletterSearchService.EnsureDeletedAsync(),
                    telegramSearchService.EnsureDeletedAsync());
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
            var postgreSqlContext = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
            var newsletterSearchService = scope.ServiceProvider
                .GetRequiredService<INewsletterSubscriptionSearchService>();
            var telegramSearchService = scope.ServiceProvider
                .GetRequiredService<ITelegramSubscriptionSearchService>();
            await postgreSqlContext.Database.EnsureCreatedAsync(cancellationToken);
            await newsletterSearchService.EnsureCreatedAsync(cancellationToken);
            await telegramSearchService.EnsureCreatedAsync(cancellationToken);
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            await using var scope = provider.CreateAsyncScope();
            var newsletterSearchService = scope.ServiceProvider
                .GetRequiredService<INewsletterSubscriptionSearchService>();
            var telegramSearchService = scope.ServiceProvider
                .GetRequiredService<ITelegramSubscriptionSearchService>();
            await newsletterSearchService.EnsureDeletedAsync(cancellationToken);
            await telegramSearchService.EnsureDeletedAsync(cancellationToken);
        }
    }
}
