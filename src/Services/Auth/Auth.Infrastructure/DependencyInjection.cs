using Auth.Domain.Interfaces;
using Auth.Infrastructure.Messaging;
using Auth.Infrastructure.Persistence;
using Auth.Infrastructure.Services;
using Auth.Infrastructure.Sinks;
using Contracts.Common;
using Contracts.Events;
using Contracts.Configurations;
using Contracts.Interfaces;
using Elasticsearch;
using Kafka.Sink;
using KafkaFlow;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Auth.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register Options
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<GrpcOptions>(configuration.GetSection(GrpcOptions.SectionName));
        services.Configure<KafkaOption>(configuration.GetSection("Kafka"));
        services.AddOptions<MediaUploadAuthorizationOptions>()
            .BindConfiguration(MediaUploadAuthorizationOptions.SectionName)
            .Validate(
                options => options.ServiceKey.Length >= 32,
                "MediaUploadAuthorization:ServiceKey must contain at least 32 characters.")
            .ValidateOnStart();
        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("JWT configuration is not configured.");
        // Database
        services.AddDbContext<AuthDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("AuthDb")));
        // JWT
        var rsa = RsaKeyHelper.CreateFromPrivateKey(jwtOptions.PrivateKey);
        services.AddSingleton(rsa);
        services.AddScoped<IJwtService, JwtService>();
        // Repositories
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IRolePermissionRepository, RolePermissionRepository>();
        services.AddScoped<IModuleRepository, ModuleRepository>();
        services.AddScoped<IModuleActionRepository, ModuleActionRepository>();
        services.AddScoped<IUserFollowRepository, UserFollowRepository>();
        services.AddScoped<ISettingRepository, SettingRepository>();
        services.AddScoped<IImportBatchReceiptRepository, ImportBatchReceiptRepository>();
        services.AddScoped<ITwoFactorRepository, TwoFactorRepository>();
        services.AddScoped<IExternalLoginRepository, ExternalLoginRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();

        // Unit of Work
        services.AddScoped<IAuthUnitOfWork, AuthUnitOfWork>();
        services.AddScoped<IMediaGrpcClientService, MediaGrpcClientService>();
        services.AddElasticsearch(
            configuration["RoleSearch:ElasticSearch"] ?? "http://localhost:9200");
        services.AddScoped<IRoleSearchService, RoleSearchService>();
        services.AddScoped<IUserSearchService, UserSearchService>();
        var redisConnectionString = configuration["Redis:ConnectionString"] ?? "redis.internal:6379";
        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(new ConfigurationOptions
        {
            EndPoints = { redisConnectionString },
            AbortOnConnectFail = false
        }));
        services.AddSingleton<IPasswordResetStore, RedisPasswordResetStore>();
        services.AddSingleton<ILoginOtpStore, RedisLoginOtpStore>();
        services.AddSingleton<IAttemptLimiter, RedisAttemptLimiter>();
        services.AddSingleton<IOneTimeTokenStore, RedisOneTimeTokenStore>();
        services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();
        services.AddScoped<IAccountDataCleaner, AccountDataCleaner>();
        services.AddAuditTrail<DatabaseAuditSink>();

        if (configuration.GetValue<bool>("Worker"))
        {
            var brokers = configuration.GetSection("Kafka:BootstrapServers").Get<string[]>()
                ?? [configuration["Kafka:BootstrapServers"] ?? "localhost:9092"];
            services.AddKafkaFlowHostedService(kafka => kafka
                .AddCluster(cluster => cluster
                    .WithBrokers(brokers)
                    .CreateTopicIfNotExists(UserNotificationTopics.Notification)
                    .AddProducer(ReaderNotificationPublisher.ProducerName, producer => producer
                        .DefaultTopic(UserNotificationTopics.Notification))
                    .AddProducer(MailEventPublisher.ProducerName, producer => producer
                        .DefaultTopic(MailEventPublisher.TopicName))));
            services.AddSingleton<IMailEventPublisher, MailEventPublisher>();
            services.AddSingleton<IReaderNotificationPublisher, ReaderNotificationPublisher>();
        }
        else
        {
            services.AddSingleton<IMailEventPublisher, NullMailEventPublisher>();
        }

        return services;
    }
}
