using Contracts.Common;
using Contracts.Configurations;
using Kafka.Sink;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Infrastructure.Health;
using Reporting.Infrastructure.Persistence;
using Reporting.Infrastructure.Projections;
using Reporting.Domain.Interfaces;

namespace Reporting.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        var connectionString = configuration.GetConnectionString("ReportingDb")
            ?? throw new InvalidOperationException("Connection string 'ReportingDb' is not configured.");

        services.AddDbContext<ReportingDbContext>(options => options.UseNpgsql(connectionString));
        services.Configure<KafkaOption>(configuration.GetSection("Kafka"));
        services.AddScoped(typeof(ReportingRepository<>));
        services.AddScoped(typeof(ReportingMirrorService<>));
        services.AddScoped<ReportingUnitOfWork>();
        services.AddScoped<IReportingUnitOfWork>(provider =>
            provider.GetRequiredService<ReportingUnitOfWork>());
        services.AddHealthChecks()
            .AddCheck<ReportingDbHealthCheck>("reporting-db");

        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("JWT configuration is not configured.");
        services.AddSingleton(RsaKeyHelper.CreateFromPublicKey(jwtOptions.PublicKey));

        return services;
    }
}
