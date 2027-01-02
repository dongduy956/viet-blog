namespace Reporting.Domain.Entities;

public sealed class ReportShortLinkEntity : IReportEntity
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public bool IsShared { get; set; }
    public bool HasPassword { get; set; }
    public bool IsActive { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string UtmCampaign { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
