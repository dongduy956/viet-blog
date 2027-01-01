using Microsoft.Extensions.DependencyInjection;
using Reporting.Application.Services;

namespace Reporting.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IdentityDashboardService>();
        services.AddScoped<MediaDashboardService>();
        services.AddScoped<MetricReportService>();
        services.AddScoped<AdminNotificationDashboardService>();
        services.AddScoped<AdminBroadcastDashboardService>();
        services.AddScoped<IAdminContentDashboardService, AdminContentDashboardService>();
        return services;
    }
}
