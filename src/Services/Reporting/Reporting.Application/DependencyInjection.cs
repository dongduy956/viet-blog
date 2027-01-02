using Grpc.Health.V1;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;

namespace Reporting.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IdentityDashboardService>();
        services.AddScoped<MediaDashboardService>();
        services.AddScoped<MetricReportService>();
        services.AddScoped<ShortLinkDashboardService>();
        services.AddScoped<AdminNotificationDashboardService>();
        services.AddScoped<AdminBroadcastDashboardService>();
        services.AddScoped<IAdminContentDashboardService, AdminContentDashboardService>();
        services.AddScoped<SystemHealthService>();
        foreach (var service in SystemHealthService.Services)
            services.AddGrpcClient<Health.HealthClient>(SystemHealthService.ClientName(service), options =>
                options.Address = new Uri(configuration[$"ServiceAddresses:{service}"]
                    ?? throw new InvalidOperationException($"ServiceAddresses:{service} must be configured.")));
        return services;
    }
}
