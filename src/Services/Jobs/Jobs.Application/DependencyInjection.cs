using CronJob;
using Jobs.Application.Broadcasts;
using Jobs.Application.Configurations;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Application.Imports;
using Jobs.Application.Services;
using Jobs.Application.Workers;
using Jobs.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Jobs.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<JobsOptions>()
            .BindConfiguration(JobsOptions.SectionName)
            .Validate(options => options.PollIntervalSeconds > 0 && options.HeartbeatSeconds > 0 &&
                options.LeaseSeconds > options.HeartbeatSeconds * 2 && options.MaxAttempts > 0 &&
                options.TimeoutMinutes > 0 && options.WaitTimeoutMinutes > 0,
                "Invalid worker timing settings.")
            .Validate(options => options.ImportMaxUploadBytes > 0 && options.ImportBatchRows is > 0 and <= 500 &&
                options.ImportBatchBytes > 0 && options.ImportTimeoutMinutes > 0 &&
                options.ExportConcurrency > 0 && options.BroadcastConcurrency > 0 &&
                options.ImportConcurrency > 0,
                "Invalid import or worker concurrency settings.")
            .Validate(options => !options.CleanupEnabled ||
                options.CleanupRetentionHours > 0 && options.CleanupBatchSize > 0,
                "Invalid job cleanup settings.")
            .Validate(options => !options.CleanupEnabled ||
                CronJobSchedule.IsValidExpression(options.CleanupCron),
                "Jobs cleanup cron expression is invalid.")
            .Validate(options => !options.CleanupEnabled ||
                CronJobSchedule.IsValidTimeZone(options.CleanupTimeZoneId),
                "Jobs cleanup time zone is invalid.")
            .Validate(options => Uri.TryCreate(options.AuthSourceUrl, UriKind.Absolute, out var authUri) &&
                authUri.Scheme is "http" or "https" &&
                Uri.TryCreate(options.JobsSourceUrl, UriKind.Absolute, out var jobsUri) &&
                jobsUri.Scheme is "http" or "https" &&
                Uri.TryCreate(options.PostSourceUrl, UriKind.Absolute, out var postUri) &&
                postUri.Scheme is "http" or "https" &&
                Uri.TryCreate(
                    options.NotificationSourceUrl,
                    UriKind.Absolute,
                    out var notificationUri) &&
                notificationUri.Scheme is "http" or "https",
                "Jobs source URLs must be HTTP(S) service addresses.")
            .ValidateOnStart();

        services.AddScoped<IJobService, JobService>();
        services.AddScoped<TransferSummaryService>();
        services.AddScoped<IImportUploadService, ImportUploadService>();
        services.AddScoped<IImportJobService, ImportJobService>();
        services.AddSingleton<BroadcastTemplateEngine>();
        services.AddSingleton<IExportDefinitionRegistry, ExportDefinitionRegistry>();
        services.AddSingleton<IImportDefinitionRegistry, ImportDefinitionRegistry>();
        services.AddScoped<ExportJobProcessor>();
        services.AddScoped<IJobProcessor>(provider =>
            provider.GetRequiredService<ExportJobProcessor>());
        services.AddScoped<BroadcastJobProcessor>();
        services.AddScoped<IJobProcessor>(provider =>
            provider.GetRequiredService<BroadcastJobProcessor>());
        services.AddScoped<ImportErrorReportWriter>();
        services.AddScoped<ImportJobProcessor>();
        services.AddScoped<IJobProcessor>(provider =>
            provider.GetRequiredService<ImportJobProcessor>());
        services.AddSingleton<ExportNotificationSocketRegistry>();
        services.AddSingleton<IExportNotificationSocketRegistry>(provider =>
            provider.GetRequiredService<ExportNotificationSocketRegistry>());
        services.AddSingleton<BroadcastNotificationSocketRegistry>();
        services.AddSingleton<IBroadcastNotificationSocketRegistry>(provider =>
            provider.GetRequiredService<BroadcastNotificationSocketRegistry>());
        services.AddSingleton<ImportNotificationSocketRegistry>();
        services.AddSingleton<IImportNotificationSocketRegistry>(provider =>
            provider.GetRequiredService<ImportNotificationSocketRegistry>());

        if (configuration.GetValue<bool>("Worker"))
        {
            services.AddHostedService<JobWorker>();
            services.AddJob<JobCleanupWorker>(provider =>
            {
                var options = provider.GetRequiredService<IOptions<JobsOptions>>().Value;
                return new CronJobSchedule(
                    options.CleanupCron,
                    options.CleanupTimeZoneId,
                    options.CleanupEnabled);
            });
        }
        return services;
    }
}
