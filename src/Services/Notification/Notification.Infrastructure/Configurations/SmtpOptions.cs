namespace Notification.Infrastructure.Configurations;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 465;
    public bool UseSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    /// <summary>Sender name. The site name from the general settings is used when this is empty.</summary>
    public string FromName { get; set; } = string.Empty;
}
