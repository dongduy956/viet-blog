using Microsoft.Extensions.DependencyInjection;
using Notification.Application.Interfaces;
using Notification.Application.Services;

namespace Notification.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<ITelegramApplicationService, TelegramApplicationService>();
        services.AddScoped<BroadcastTrackingService>();
        services.AddScoped<UserNotificationService>();
        services.AddScoped<INewsletterApplicationService, NewsletterApplicationService>();
        return services;
    }
}
