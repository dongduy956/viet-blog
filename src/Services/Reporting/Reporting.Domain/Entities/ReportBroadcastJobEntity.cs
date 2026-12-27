namespace Reporting.Domain.Entities;

public sealed class ReportBroadcastJobEntity : IReportEntity
{
    public long Id { get; set; }
    public long RequestedBy { get; set; }
    public string Status { get; set; } = string.Empty;
    public long Progress { get; set; }
    public int Attempts { get; set; }
    public bool IsScheduled { get; set; }
    public DateTime? ScheduledAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime EntityUpdatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string Channel { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public int RecipientCount { get; set; }
    public int Succeeded { get; set; }
    public int Failed { get; set; }
}
