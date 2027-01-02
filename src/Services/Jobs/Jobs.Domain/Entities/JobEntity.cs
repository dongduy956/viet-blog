namespace Jobs.Domain.Entities;

public enum JobType
{
    Export,
    Broadcast,
    Import
}

public enum BroadcastChannel
{
    Email,
    Sms,
    Zns,
    Telegram
}

public enum JobStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
    /// <summary>A broadcast that somebody stopped before it was sent.</summary>
    Cancelled
}

public sealed class JobEntity
{
    public long Id { get; set; }
    public JobType JobType { get; set; }
    public long RequestedBy { get; set; }
    public string RequestJson { get; set; } = "{}";
    public JobStatus Status { get; set; } = JobStatus.Pending;
    public long Progress { get; set; }
    public int Attempts { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTime? LeaseExpiresAt { get; set; }
    public string? FileName { get; set; }
    public string? FileKey { get; set; }
    public long? FileSize { get; set; }
    public string? ResultJson { get; set; }
    public string? Error { get; set; }
    public DateTime? ScheduledAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
