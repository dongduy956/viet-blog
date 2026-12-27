using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Reporting.Infrastructure.Health;
using Reporting.Infrastructure.Persistence;

namespace Tests;

[Collection("reporting_api")]
public sealed class reporting_db_health_check_test(host_reporting host)
{
    [Fact]
    public async Task reporting_database_is_healthy()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
        var healthCheck = new ReportingDbHealthCheck(dbContext);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task missing_database_provider_is_unhealthy()
    {
        var options = new DbContextOptionsBuilder<ReportingDbContext>().Options;
        await using var dbContext = new ReportingDbContext(options);
        var healthCheck = new ReportingDbHealthCheck(dbContext);

        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.NotNull(result.Exception);
    }
}


