namespace Reporting.Domain.Entities;

public sealed class ReportSeriesEntity : IReportEntity
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime EntityUpdatedAt { get; set; }
}
