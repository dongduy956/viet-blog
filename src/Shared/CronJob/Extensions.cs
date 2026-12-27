using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CronJob;

public static class Extensions
{
    public static IServiceCollection AddJob<TJob>(
        this IServiceCollection services,
        string cronExpression,
        string timeZoneId,
        bool enabled = true)
        where TJob : class, ICronJob
    {
        return services.AddJob<TJob>(
            _ => new CronJobSchedule(cronExpression, timeZoneId, enabled));
    }

    public static IServiceCollection AddJob<TJob>(
        this IServiceCollection services,
        Func<IServiceProvider, CronJobSchedule> scheduleFactory)
        where TJob : class, ICronJob
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(scheduleFactory);

        services.TryAddScoped<TJob>();
        services.TryAddSingleton(new CronJobRegistration<TJob>(scheduleFactory));
        services.AddHostedService<CronJobHostedService<TJob>>();
        return services;
    }
}
