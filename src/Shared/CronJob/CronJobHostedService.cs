using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CronJob;

internal sealed class CronJobHostedService<TJob>(
    IServiceProvider serviceProvider,
    IServiceScopeFactory scopeFactory,
    CronJobRegistration<TJob> registration,
    ILogger<CronJobHostedService<TJob>> logger) : BackgroundService
    where TJob : class, ICronJob
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var schedule = registration.CreateSchedule(serviceProvider);
        if (!schedule.Enabled)
        {
            logger.LogInformation("Cron job {JobName} is disabled", typeof(TJob).Name);
            return;
        }

        var expression = schedule.ParseExpression();
        var timeZone = schedule.ResolveTimeZone();

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTimeOffset.UtcNow;
            var nextRun = CronJobSchedule.GetNextRunUtc(expression, now, timeZone);
            logger.LogInformation(
                "Next {JobName} run is scheduled for {NextRun} ({TimeZoneId})",
                typeof(TJob).Name,
                TimeZoneInfo.ConvertTime(nextRun, timeZone),
                timeZone.Id);

            try
            {
                await Task.Delay(nextRun - now, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var job = scope.ServiceProvider.GetRequiredService<TJob>();
                await job.ExecuteAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Cron job {JobName} execution failed", typeof(TJob).Name);
            }
        }
    }
}
