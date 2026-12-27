using Microsoft.Extensions.DependencyInjection;

namespace Elasticsearch;

public static class Extensions
{
    public static IHttpClientBuilder AddElasticsearch(
        this IServiceCollection services,
        Uri baseAddress) =>
        services.AddHttpClient<IElasticsearchClient, ElasticsearchClient>(client =>
            client.BaseAddress = baseAddress);

    public static IHttpClientBuilder AddElasticsearch(
        this IServiceCollection services,
        string baseAddress) =>
        services.AddElasticsearch(new Uri(baseAddress));
}
