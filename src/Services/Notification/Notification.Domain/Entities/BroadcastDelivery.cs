namespace Notification.Domain.Entities;

public sealed class BroadcastDelivery
{
    public long Id { get; set; }
    public long BroadcastId { get; set; }
    public int Position { get; set; }
    public long? ChatId { get; set; }
    public long? MessageId { get; set; }
    public string[] Links { get; set; } = [];
    public bool WebTracking { get; set; }
    public string Status { get; set; } = "sending";
    public DateTime AttemptAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }
}

public sealed class BroadcastInteraction
{
    public long Id { get; set; }
    public long DeliveryId { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Kind { get; set; } = "";
    public int? Link { get; set; }
    public long? ReplyId { get; set; }
    public int? Rating { get; set; }
    public string? Feedback { get; set; }
}
