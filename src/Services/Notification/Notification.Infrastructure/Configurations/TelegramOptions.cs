namespace Notification.Infrastructure.Configurations;

public class TelegramOptions
{
    public const string SectionName = "Telegram";
    public string BotToken { get; set; } = string.Empty;
    public string BotUsername { get; set; } = "AppNotificationBot";
    public bool PollingEnabled { get; set; } = true;
    public int PollingTimeoutSeconds { get; set; } = 30;
    public int RetryDelaySeconds { get; set; } = 5;
    public string WebhookSecretToken { get; set; } = string.Empty;
}
