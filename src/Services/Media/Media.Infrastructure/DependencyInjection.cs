using Contracts.Common;
using Contracts.Configurations;
using Media.Domain.Interfaces;
using Media.Infrastructure.Configurations;
using Media.Infrastructure.Persistence;
using Media.Infrastructure.Services;
using Media.Infrastructure.Sinks;
using Kafka.Sink;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Media.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register Options
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<KafkaOption>(configuration.GetSection("Kafka"));
        services.AddOptions<MediaUploadAuthorizationOptions>()
            .BindConfiguration(MediaUploadAuthorizationOptions.SectionName)
            .Validate(
                options => options.ServiceKey.Length >= 32,
                "MediaUploadAuthorization:ServiceKey must contain at least 32 characters.")
            .ValidateOnStart();

        var connectionString = configuration.GetConnectionString("MediaDb")
            ?? throw new InvalidOperationException("Connection string 'MediaDb' is not configured.");

        services.AddDbContext<MediaDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IMediaFileRepository, MediaFileRepository>();
        services.AddScoped<IMediaUnitOfWork, MediaUnitOfWork>();
        services.AddScoped<IMediaFileSearchService, MediaFileSearchService>();

        // Storage
        var storageOptions = configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>() ?? new();
        services.AddSingleton<IFileStorageService>(_ =>
            new LocalFileStorageService(storageOptions.LocalPath, storageOptions.BaseUrl));

        // JWT (verify only)
        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
        ?? throw new InvalidOperationException("JwtOptions is not configured.");
        var rsa = RsaKeyHelper.CreateFromPublicKey(jwtOptions.PublicKey);
        services.AddSingleton(rsa);

        return services;
    }
}
