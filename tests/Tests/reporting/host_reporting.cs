extern alias GatewayApi;
extern alias ReportingGrpc;

using System.Security.Cryptography;
using Contracts.Common;
using Contracts.Configurations;
using Gateway.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[CollectionDefinition("reporting_api")]
public class host_reporting_collection : ICollectionFixture<host_reporting> { }

public class host_reporting : IDisposable
{
    public readonly WebApplicationFactory<ReportingGrpc::Program> Host;
    public readonly WebApplicationFactory<GatewayApi::Program> GatewayHost;
    public HttpClient Client { get; }
    public HttpClient GatewayClient { get; }
    public string PublicKeyPem { get; } = TestSecurityConfiguration.JwtPublicKey;

    private static readonly string DbName = $"reporting_test_{Guid.NewGuid():N}";

    public host_reporting()
    {
        ReportingWeb? host = null;
        ReportingGatewayWeb? gatewayHost = null;
        try
        {
            host = new ReportingWeb(DbName, PublicKeyPem);
            var client = host.CreateClient();
            gatewayHost = new ReportingGatewayWeb(host, PublicKeyPem);
            var gatewayClient = gatewayHost.CreateClient();
            Host = host;
            Client = client;
            GatewayHost = gatewayHost;
            GatewayClient = gatewayClient;
        }
        catch
        {
            try
            {
                gatewayHost?.Dispose();
                host?.Dispose();
            }
            finally
            {
                TestPostgresDatabase.Drop(DbName);
            }
            throw;
        }
    }

    public async Task ResetAsync()
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public void Dispose()
    {
        try
        {
            GatewayClient.Dispose();
            Client.Dispose();
            try
            {
                GatewayHost.DisposeAsync().GetAwaiter().GetResult();
            }
            finally
            {
                Host.DisposeAsync().GetAwaiter().GetResult();
            }
        }
        finally
        {
            TestPostgresDatabase.Drop(DbName);
        }
    }
}

internal class ReportingWeb(string dbName, string publicKeyPem) : WebApplicationFactory<ReportingGrpc::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            "ConnectionStrings:ReportingDb",
            $"Host=postgres.internal;Port=5432;Database={dbName};Username=postgres;Password=postgres");
        builder.UseSetting("Jwt:PublicKey", publicKeyPem);
        builder.UseSetting("Worker", "false");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.ConfigureServices(services =>
        {
            services.AddHostedService<InitStartUp>();
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<RSA>();
            services.AddSingleton<RSA>(_ => RsaKeyHelper.CreateFromPublicKey(publicKeyPem));
            services.PostConfigure<JwtOptions>(options =>
            {
                options.PublicKey = publicKeyPem;
                options.Issuer = "app-auth";
                options.Audience = "app-services";
            });
        });

        base.ConfigureWebHost(builder);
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
            var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

internal sealed class ReportingGatewayWeb(
    WebApplicationFactory<ReportingGrpc::Program> reporting,
    string publicKeyPem,
    bool reportingUnavailable = false) : WebApplicationFactory<GatewayApi::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Logging:LogLevel:Default", "Critical");
        builder.UseSetting("Jwt:PublicKey", publicKeyPem);
        builder.UseSetting("Gateway:RateLimit:PermitLimit", int.MaxValue.ToString());
        if (reportingUnavailable)
            builder.UseSetting("ServiceAddresses:Reporting", "http://127.0.0.1:1");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<RSA>();
            services.AddSingleton<RSA>(_ => RsaKeyHelper.CreateFromPublicKey(publicKeyPem));
            services.RemoveAll<RsaSecurityKey>();
            services.AddSingleton(provider => new RsaSecurityKey(
                provider.GetRequiredService<RSA>())
            {
                CryptoProviderFactory = new CryptoProviderFactory
                {
                    CacheSignatureProviders = false
                }
            });
            services.PostConfigure<JwtOptions>(options =>
            {
                options.PublicKey = publicKeyPem;
                options.Issuer = "app-auth";
                options.Audience = "app-services";
            });
            if (!reportingUnavailable)
            {
                services.AddHttpClient(GrpcDispatcher.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => reporting.Server.CreateHandler());
            }
        });

        base.ConfigureWebHost(builder);
    }
}
