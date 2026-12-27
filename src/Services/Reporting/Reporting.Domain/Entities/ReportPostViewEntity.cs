namespace Reporting.Domain.Entities;

public sealed class ReportPostViewEntity : IReportEntity
{
    public long Id { get; set; }
    public long PostId { get; set; }
    public DateTime ViewedAt { get; set; }
}
