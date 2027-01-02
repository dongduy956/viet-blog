namespace Notification.Domain.Entities;

/// <summary>News in the bell of one person.</summary>
public class UserNotificationEntity
{
    public long Id { get; set; }
    public long RecipientId { get; set; }
    /// <summary>The same event is stored once per person, even when Kafka delivers it again.</summary>
    public string EventId { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string ActorName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}
