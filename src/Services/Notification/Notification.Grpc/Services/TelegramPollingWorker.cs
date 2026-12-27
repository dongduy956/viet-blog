using Notification.Domain.Interfaces;
using Notification.Infrastructure.Configurations;
using Microsoft.Extensions.Options;

namespace Notification.Grpc.Services;

public sealed class TelegramPollingWorker(
    ITelegramBotClient botClient,
    TelegramUpdateProcessor updateProcessor,
    IOptions<TelegramOptions> options,
    ILogger<TelegramPollingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.PollingEnabled)
        {
            logger.LogInformation("Telegram polling is disabled.");
            return;
        }

        long offset = 0;
        logger.LogInformation("Telegram polling worker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var updates = await botClient.GetUpdatesAsync(
                    offset,
                    settings.PollingTimeoutSeconds,
                    stoppingToken);
                foreach (var update in updates)
                {
                    await updateProcessor.ProcessAsync(update, stoppingToken);
                    offset = Math.Max(offset, update.UpdateId + 1);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Telegram polling failed; retrying.");
                await Task.Delay(
                    TimeSpan.FromSeconds(Math.Max(1, settings.RetryDelaySeconds)),
                    stoppingToken);
            }
        }
    }
}
