using Contracts.Configurations;
using Contracts.Events;
using Jobs.Application.Interfaces;
using Jobs.Domain.Interfaces;
using Jobs.Infrastructure.Broadcasts;
using Jobs.Infrastructure.Exports;
using Jobs.Infrastructure.Imports;
using Jobs.Infrastructure.Persistence;
using Jobs.Infrastructure.Sinks;
using Elasticsearch;
using Kafka.Sink;
using KafkaFlow;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Jobs.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<ExportSourceOptions>()
            .BindConfiguration(ExportSourceOptions.SectionName)
            .Validate(options => options.ServiceKey.Length >= 32,
                "Exports:ServiceKey must contain at least 32 characters.")
            .ValidateOnStart();
        services.Configure<KafkaOption>(configuration.GetSection("Kafka"));
        var connectionString = configuration.GetConnectionString("JobsDb")
            ?? throw new InvalidOperationException("Connection string 'JobsDb' is not configured.");
        services.AddDbContext<JobsDbContext>(options => options.UseNpgsql(connectionString));
        services.AddElasticsearch(
            configuration["BroadcastJobSearch:ElasticSearch"] ??
            "http://localhost:9200");

        services.AddScoped<IExportJobRepository, ExportJobRepository>();
        services.AddScoped<IImportUploadRepository, ImportUploadRepository>();
        services.AddScoped<IJobsUnitOfWork, JobsUnitOfWork>();
        services.AddScoped<BroadcastJobSearchService>();
        services.AddScoped<IBroadcastJobSearchService>(provider =>
            provider.GetRequiredService<BroadcastJobSearchService>());
        services.AddScoped<IJobQueue, JobQueue>();
        services.AddSingleton<IExportFileStore, ExportFileStore>();
        services.AddSingleton<IExportReader, GrpcExportReader>();
        services.AddSingleton<ExportGrpcChannels>();
        services.AddSingleton<IImportFileStore, ImportFileStore>();
        services.AddSingleton<ImportGrpcChannels>();
        services.AddSingleton<IImportBatchWriter, GrpcImportBatchWriter>();

        if (configuration.GetValue<bool>("Worker"))
        {
            var brokers = configuration.GetSection("Kafka:BootstrapServers").Get<string[]>()
                ?? [configuration["Kafka:BootstrapServers"] ?? "localhost:9092"];
            services.AddKafkaFlowHostedService(kafka => kafka
                .AddCluster(cluster =>
                {
                    cluster.WithBrokers(brokers);
                    cluster.AddProducer(
                        EmailBroadcastChannelPublisher.ProducerName,
                        producer => producer.DefaultTopic(MailEventTopics.Mail));
                    cluster.AddProducer(
                        TelegramBroadcastChannelPublisher.ProducerName,
                        producer => producer.DefaultTopic(TelegramEventTopics.Message));
                }));
            services.AddSingleton<IBroadcastChannelPublisher, EmailBroadcastChannelPublisher>();
            services.AddSingleton<IBroadcastChannelPublisher, TelegramBroadcastChannelPublisher>();
        }

        return services;
    }
}
