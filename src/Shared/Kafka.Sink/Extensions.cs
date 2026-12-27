using Microsoft.Extensions.DependencyInjection;

namespace Kafka.Sink;

public static class Extensions
{
    public static void AddDbSinkServices<TSink>(this IServiceCollection services)
        where TSink : class, IDbSinkClient
    {
        services.AddScoped<TSink>();
        services.AddHostedService<DbSinkService<TSink>>();
    }

    public static void AddKafkaSinkServices<TSink, TKey, TValue>(this IServiceCollection services)
        where TSink : KafkaSink<TKey, TValue>
    {
        services.AddScoped<TSink>();
        services.AddHostedService<KafkaSinkService<TSink, TKey, TValue>>();
    }
}
