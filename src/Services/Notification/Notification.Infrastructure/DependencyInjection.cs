using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Notification.Domain.Interfaces;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Configurations;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Events;
using Notification.Infrastructure.Messaging;
using Notification.Infrastructure.Sinks;
using Elasticsearch;
using Kafka.Sink;
using KafkaFlow;
using KafkaFlow.Configuration;
using KafkaFlow.Consumers.DistributionStrategies;

namespace Notification.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register Options
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<KafkaOption>(configuration.GetSection("Kafka"));
        services.AddOptions<TelegramOptions>()
            .BindConfiguration(TelegramOptions.SectionName)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.BotToken),
                "Telegram:BotToken is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.BotUsername),
                "Telegram:BotUsername is required.")
            .Validate(
                options => options.PollingTimeoutSeconds > 0 && options.RetryDelaySeconds > 0,
                "Telegram timing settings must be positive.")
            .Validate(
                options => options.PollingEnabled ||
                    IsValidTelegramWebhookSecret(options.WebhookSecretToken),
                "Telegram:WebhookSecretToken must contain 1-256 letters, digits, underscores, or hyphens when polling is disabled.")
            .ValidateOnStart();
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));

        var connectionString = configuration.GetConnectionString("NotificationDb")
            ?? throw new InvalidOperationException("Connection string 'NotificationDb' is not configured.");

        services.AddDbContext<NotificationDbContext>(options =>
            options.UseNpgsql(connectionString));
        services.AddElasticsearch(
            configuration["NewsletterSubscriptionSearch:ElasticSearch"] ??
            "http://localhost:9200");

        services.AddScoped<ITelegramSubscriptionRepository, TelegramSubscriptionRepository>();
        services.AddScoped<ITelegramConnectTokenRepository, TelegramConnectTokenRepository>();
        services.AddScoped<INewsletterSubscriptionRepository, NewsletterSubscriptionRepository>();
        services.AddScoped<INotificationUnitOfWork, NotificationUnitOfWork>();
        services.AddScoped<
            INewsletterSubscriptionSearchService,
            NewsletterSubscriptionSearchService>();
        services.AddScoped<
            ITelegramSubscriptionSearchService,
            TelegramSubscriptionSearchService>();
        services.AddSingleton<ILiquidMailTemplateRenderer, LiquidMailTemplateRenderer>();
        services.AddSingleton<ISmtpMailSender, SmtpMailSender>();
        var publicUrl = configuration["BroadcastTracking:PublicUrl"] ?? "";
        var signingKey = configuration["BroadcastTracking:SigningKey"] ?? "";
        if (!string.IsNullOrWhiteSpace(publicUrl) && signingKey.Trim().Length < 32)
            throw new InvalidOperationException(
                "BroadcastTracking:SigningKey must contain at least 32 characters when PublicUrl is configured.");
        services.AddSingleton(new BroadcastLinkCodec(signingKey));
        services.AddSingleton(new NewsletterLinks(
            configuration["SiteUrl"] ?? "http://localhost:3000",
            configuration[$"{ExportSourceOptions.SectionName}:ServiceKey"] ?? string.Empty));
        services.AddSingleton<UserNotificationEventHandler>();
        services.AddScoped(provider => new BroadcastDeliverySender(
            provider.GetRequiredService<NotificationDbContext>(), publicUrl,
            provider.GetRequiredService<BroadcastLinkCodec>()));
        services.AddSingleton<ITelegramBotClient, TelegramBotApiClient>();

        // JWT (verify only)
        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("JWT configuration is not configured.");
        var rsa = RsaKeyHelper.CreateFromPublicKey(jwtOptions.PublicKey);
        services.AddSingleton(rsa);

        if (configuration.GetValue<bool>("Worker"))
        {
            var brokers = configuration.GetSection("Kafka:BootstrapServers").Get<string[]>()
                ?? [configuration["Kafka:BootstrapServers"] ?? "localhost:9092"];
            var mailGroupId = configuration["Kafka:MailEventGroup"] ?? "app-notification-mail";
            var telegramGroupId = configuration["Kafka:TelegramEventGroup"]
                ?? "app-notification-telegram";
            services.AddSingleton<INotificationMailPublisher, NotificationMailPublisher>();
            services.AddKafkaFlowHostedService(kafka => kafka
                .AddCluster(cluster =>
                {
                    cluster.WithBrokers(brokers);
                    cluster.CreateTopicIfNotExists(MailEventTopics.Mail);
                    cluster.AddProducer(NotificationMailPublisher.ProducerName, producer => producer
                        .DefaultTopic(MailEventTopics.Mail));

                    cluster.CreateTopicIfNotExists(UserNotificationTopics.Notification);
                    cluster.AddConsumer(consumer => consumer
                        .Topic(UserNotificationTopics.Notification)
                        .WithGroupId(configuration["Kafka:UserNotificationGroup"] ?? "app-notification-user")
                        .WithAutoOffsetReset(AutoOffsetReset.Earliest)
                        .WithName(nameof(UserNotificationEventHandler))
                        .WithBufferSize(100)
                        .WithWorkersCount(2)
                        .AddMiddlewares(middlewares => middlewares
                            .AddTypedHandlers(handlers => handlers.AddHandler<UserNotificationEventHandler>())));
                    cluster.AddConsumer(consumer => consumer
                        .Topic(MailEventTopics.Mail)
                        .WithGroupId(mailGroupId)
                        .WithAutoOffsetReset(AutoOffsetReset.Latest)
                        .WithName(nameof(MailEventHandler))
                        .WithBufferSize(100)
                        .WithWorkersCount(4)
                        .WithWorkerDistributionStrategy<FreeWorkerDistributionStrategy>()
                        .AddMiddlewares(middlewares => middlewares
                            .AddTypedHandlers(handlers => handlers.AddHandler<MailEventHandler>())));

                    cluster.CreateTopicIfNotExists(TelegramEventTopics.Message);
                    cluster.AddConsumer(consumer => consumer
                        .Topic(TelegramEventTopics.Message)
                        .WithGroupId(telegramGroupId)
                        .WithAutoOffsetReset(AutoOffsetReset.Latest)
                        .WithName(nameof(TelegramEventHandler))
                        .WithBufferSize(100)
                        .WithWorkersCount(4)
                        .WithWorkerDistributionStrategy<FreeWorkerDistributionStrategy>()
                        .AddMiddlewares(middlewares => middlewares
                            .AddTypedHandlers(handlers =>
                                handlers.AddHandler<TelegramEventHandler>())));
                }));
        }
        else
        {
            services.AddSingleton<INotificationMailPublisher, NullNotificationMailPublisher>();
        }

        return services;
    }

    private static bool IsValidTelegramWebhookSecret(string value) =>
        value.Length is >= 1 and <= 256 &&
        value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '_' or '-');
}
