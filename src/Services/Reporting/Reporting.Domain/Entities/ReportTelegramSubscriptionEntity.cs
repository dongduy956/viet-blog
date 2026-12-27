namespace Reporting.Domain.Entities;

public sealed class ReportTelegramSubscriptionEntity : IReportEntity
{
    public long Id { get; set; }
    public long? UserId { get; set; }
    public long TelegramUserId { get; set; }
    public bool IsActive { get; set; }
    public DateTime SubscribedAt { get; set; }
    public DateTime? UnsubscribedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime EntityUpdatedAt { get; set; }
}
