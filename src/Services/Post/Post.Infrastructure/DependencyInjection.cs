using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Post.Domain.Interfaces;
using Post.Infrastructure.Persistence;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Interfaces;
using Elasticsearch;
using Kafka.Sink;
using Post.Infrastructure.Messaging;
using Post.Infrastructure.Sinks;
using Contracts.Events;
using KafkaFlow;

namespace Post.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register Options
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<KafkaOption>(configuration.GetSection("Kafka"));

        var connectionString = configuration.GetConnectionString("PostDb")
            ?? throw new InvalidOperationException("Connection string 'PostDb' is not configured.");

        services.AddDbContext<PostDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IPostRepository, PostRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ITagRepository, TagRepository>();
        services.AddScoped<ICommentRepository, CommentRepository>();
        services.AddScoped<ISeriesRepository, SeriesRepository>();
        services.AddScoped<ISavedPostRepository, SavedPostRepository>();
        services.AddScoped<IPostViewRepository, PostViewRepository>();
        services.AddScoped<IShortLinkRepository, ShortLinkRepository>();
        services.AddScoped<IImportBatchReceiptRepository, ImportBatchReceiptRepository>();
        services.AddScoped<IPostUnitOfWork, PostUnitOfWork>();
        services.AddElasticsearch(configuration["PostSearch:ElasticSearch"] ?? "http://localhost:9200");
        services.AddScoped<IPostSearchService, PostSearchService>();
        services.AddScoped<ICommentSearchService, CommentSearchService>();
        services.AddScoped<IPostViewSearchService, PostViewSearchService>();
        services.AddScoped<ICategorySearchService, CategorySearchService>();
        services.AddScoped<ISeriesSearchService, SeriesSearchService>();
        services.AddScoped<ITagSearchService, TagSearchService>();
        services.AddScoped<IShortLinkSearchService, ShortLinkSearchService>();

        services.AddSingleton<IFollowerDirectory, FollowerDirectory>();
        if (configuration.GetValue<bool>("Worker"))
        {
            services.AddSingleton<IReaderNotificationPublisher, ReaderNotificationPublisher>();
            var brokers = configuration.GetSection("Kafka:BootstrapServers").Get<string[]>()
                ?? [configuration["Kafka:BootstrapServers"] ?? "localhost:9092"];
            services.AddKafkaFlowHostedService(kafka => kafka.AddCluster(cluster => cluster
                .WithBrokers(brokers)
                .CreateTopicIfNotExists(UserNotificationTopics.Notification)
                .AddProducer(ReaderNotificationPublisher.ProducerName, producer => producer
                    .DefaultTopic(UserNotificationTopics.Notification))));
        }

        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("JWT configuration is not configured.");
        var rsa = RsaKeyHelper.CreateFromPublicKey(jwtOptions.PublicKey);
        services.AddSingleton(rsa);

        return services;
    }
}
