namespace Reporting.Domain.Entities;

public sealed class ReportTagEntity : IReportEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime EntityUpdatedAt { get; set; }
}
