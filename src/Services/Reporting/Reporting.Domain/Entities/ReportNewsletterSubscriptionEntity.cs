namespace Reporting.Domain.Entities;

public sealed class ReportNewsletterSubscriptionEntity : IReportEntity
{
    public long Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime SubscribedAt { get; set; }
    public DateTime? UnsubscribedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime EntityUpdatedAt { get; set; }
}
