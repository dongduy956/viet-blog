namespace Auth.Domain.Entities;

public class AuditLogEntity
{
    public long Id { get; set; }
    /// <summary>Given by the service that reports the change, so that sending it again adds nothing.</summary>
    public string? EventId { get; set; }
    public long? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public long? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; }
}
