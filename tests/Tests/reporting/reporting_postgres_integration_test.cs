using System.Data.Common;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Contracts.Configurations;
using Contracts.Protos.Media;
using Contracts.Protos.Reporting;
using Contracts.Results;
using Grpc.Core;
using Grpc.Net.Client;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class reporting_postgres_integration_test(host_reporting host)
{
    private static readonly string[] ExpectedTables =
    [
        "report_broadcast_jobs",
        "report_categories",
        "report_comments",
        "report_media_files",
        "report_newsletter_subscriptions",
        "report_post_views",
        "report_posts",
        "report_roles",
        "report_series",
        "report_short_link_clicks",
        "report_short_links",
        "report_tags",
        "report_telegram_subscriptions",
        "report_users"
    ];

    [Fact]
    public async Task fresh_postgres_has_migration_tables_primary_keys_and_dashboard_indexes()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();

        var migrationCount = await ScalarAsync<long>(connection, """
            SELECT COUNT(*)
            FROM "__EFMigrationsHistory"
            WHERE "MigrationId" = '20261018075410_InitialCreate';
            """);
        Assert.Equal(1, migrationCount);

        var tables = await StringsAsync(connection, """
            SELECT tablename
            FROM pg_tables
            WHERE schemaname = 'public' AND tablename LIKE 'report_%'
            ORDER BY tablename;
            """);
        Assert.Equal(ExpectedTables, tables);

        var primaryKeyCount = await ScalarAsync<long>(connection, """
            SELECT COUNT(*)
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = 'public'
              AND t.relname LIKE 'report_%'
              AND c.contype = 'p';
            """);
        Assert.Equal(14, primaryKeyCount);

        var indexes = await StringsAsync(connection, """
            SELECT indexname
            FROM pg_indexes
            WHERE schemaname = 'public' AND indexname LIKE 'idx_report_%'
            ORDER BY indexname;
            """);
        Assert.Contains("idx_report_users_active_created", indexes);
        Assert.Contains("idx_report_posts_status_created", indexes);
        Assert.Contains("idx_report_media_created", indexes);
        Assert.Contains("idx_report_broadcast_status_created", indexes);
        Assert.True(indexes.Count >= 20);
    }

    [Fact]
    public async Task readiness_endpoint_reports_real_reporting_database_as_healthy()
    {
        using var response = await host.Client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("healthy", payload.RootElement.GetProperty("status").GetString());
        var checks = payload.RootElement.GetProperty("checks");
        Assert.Equal("healthy", checks.GetProperty("reporting-db").GetProperty("status").GetString());
    }

    [Fact]
    public async Task postgres_planner_can_use_period_and_recent_dashboard_indexes()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();

        await ExecuteAsync(connection, "SET enable_seqscan = off;");
        try
        {
            var postPlan = await ExplainAsync(connection, """
                SELECT id
                FROM report_posts
                WHERE status = 'Published' AND created_at >= NOW() - INTERVAL '30 days'
                ORDER BY created_at DESC
                LIMIT 10;
                """);
            Assert.Contains("idx_report_posts_status_created", postPlan, StringComparison.Ordinal);

            var mediaPlan = await ExplainAsync(connection, """
                SELECT id
                FROM report_media_files
                WHERE created_at >= NOW() - INTERVAL '30 days'
                ORDER BY created_at DESC
                LIMIT 10;
                """);
            Assert.Contains("idx_report_media_created", mediaPlan, StringComparison.Ordinal);

            var broadcastPlan = await ExplainAsync(connection, """
                SELECT id
                FROM report_broadcast_jobs
                WHERE status = 'Completed' AND created_at >= NOW() - INTERVAL '30 days'
                ORDER BY created_at DESC
                LIMIT 10;
                """);
            Assert.Contains("idx_report_broadcast_status_created", broadcastPlan, StringComparison.Ordinal);
        }
        finally
        {
            await ExecuteAsync(connection, "SET enable_seqscan = on;");
        }
    }

    [Fact]
    public async Task postgres_io_honors_cancellation()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT pg_sleep(5);";
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        var stopwatch = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await command.ExecuteNonQueryAsync(cancellation.Token));

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task gateway_forwards_dashboard_permissions_to_reporting()
    {
        var expectedPublicKey = host.PublicKeyPem;
        var gatewayKey = host.GatewayHost.Services.GetRequiredService<RsaSecurityKey>();
        Assert.Equal(expectedPublicKey, gatewayKey.Rsa!.ExportSubjectPublicKeyInfoPem());
        var gatewayJwt = host.GatewayHost.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        Assert.Equal("app-auth", gatewayJwt.Issuer);
        Assert.Equal("app-services", gatewayJwt.Audience);

        var reportingKey = host.Host.Services.GetRequiredService<RSA>();
        Assert.Equal(expectedPublicKey, reportingKey.ExportSubjectPublicKeyInfoPem());
        var reportingJwt = host.Host.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        Assert.Equal("app-auth", reportingJwt.Issuer);
        Assert.Equal("app-services", reportingJwt.Audience);

        var client = host.GatewayClient;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token("users:1"));

        using var response = await client.GetAsync("/api/admin/dashboard/identity?days=7&topLimit=3");
        var responseText = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200 but got {(int)response.StatusCode}: {responseText}");
        using var payload = JsonDocument.Parse(responseText);
        var data = payload.RootElement.GetProperty("data");
        Assert.True(data.GetProperty("canReadUsers").GetBoolean());
        Assert.False(data.TryGetProperty("canReadRoles", out var canReadRoles) && canReadRoles.GetBoolean());
    }

    [Fact]
    public async Task gateway_returns_content_comparison_and_hides_restricted_rankings()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/dashboard/content?days=7&topLimit=3");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token("posts:1"));
        using var response = await host.GatewayClient.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = payload.RootElement.GetProperty("data");
        Assert.Equal(7, data.GetProperty("activity").GetArrayLength());
        Assert.True(data.GetProperty("previousTotals").TryGetProperty("date", out _));
        Assert.False(data.TryGetProperty("periodAuthors", out _));
        Assert.False(data.TryGetProperty("periodCategories", out _));
    }

    [Theory]
    [InlineData("short_links:1", HttpStatusCode.OK)]
    [InlineData("posts:1", HttpStatusCode.Forbidden)]
    public async Task gateway_checks_link_access_and_returns_the_requested_days(string permission, HttpStatusCode status)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/dashboard/short-links?days=7&topLimit=3");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(permission));
        using var response = await host.GatewayClient.SendAsync(request);
        Assert.Equal(status, response.StatusCode);
        if (status != HttpStatusCode.OK) return;
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = payload.RootElement.GetProperty("data");
        Assert.Equal(7, data.GetProperty("activity").GetArrayLength());
        Assert.True(data.TryGetProperty("previousTotals", out _));
    }

    [Fact]
    public async Task gateway_returns_service_unavailable_when_reporting_is_down()
    {
        await using var gateway = new ReportingGatewayWeb(host.Host, host.PublicKeyPem, reportingUnavailable: true);
        using var client = gateway.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            Token("media:1"));

        using var response = await client.GetAsync("/api/admin/dashboard/media?days=7&topLimit=3");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task grpc_forbidden_service_result_maps_to_response_contract()
    {
        using var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpHandler = host.Host.Server.CreateHandler()
        });
        var client = new ReportingGrpcService.ReportingGrpcServiceClient(channel);
        var headers = new Metadata
        {
            { "Authorization", $"Bearer {Token("users:1")}" }
        };

        using var call = client.GetAdminMediaDashboardAsync(
            new AdminMediaDashboardQuery { Days = 7, TopLimit = 3 },
            new CallOptions(headers));
        var response = await call.ResponseAsync;
        var result = response.GetResponseResult();

        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.Equal(403, result.StatusCode);
        var error = Assert.Single(result.Errors);
        Assert.Equal("forbidden", error.Code);
        Assert.Equal("Insufficient permissions", error.Message);
    }

    private static async Task<T> ScalarAsync<T>(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync();
        return (T)Convert.ChangeType(value!, typeof(T));
    }

    private static async Task<List<string>> StringsAsync(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();
        var values = new List<string>();
        while (await reader.ReadAsync()) values.Add(reader.GetString(0));
        return values;
    }

    private static async Task ExecuteAsync(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<string> ExplainAsync(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"EXPLAIN (COSTS OFF) {sql}";
        await using var reader = await command.ExecuteReaderAsync();
        var lines = new List<string>();
        while (await reader.ReadAsync()) lines.Add(reader.GetString(0));
        return string.Join(Environment.NewLine, lines);
    }

    private static string Token(params string[] permissions)
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(TestSecurityConfiguration.JwtPrivateKey);
        var signingKey = new RsaSecurityKey(rsa)
        {
            CryptoProviderFactory = new CryptoProviderFactory
            {
                CacheSignatureProviders = false
            }
        };
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "1") };
        claims.AddRange(permissions.Select(permission => new Claim("perm", permission)));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "app-auth",
            "app-services",
            claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                signingKey,
                SecurityAlgorithms.RsaSha256)));
    }
}
