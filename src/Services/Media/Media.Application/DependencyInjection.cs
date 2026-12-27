using Microsoft.Extensions.DependencyInjection;
using Media.Application.Interfaces;
using Media.Application.Services;

namespace Media.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IMediaApplicationService, MediaApplicationService>();
        return services;
    }
}
