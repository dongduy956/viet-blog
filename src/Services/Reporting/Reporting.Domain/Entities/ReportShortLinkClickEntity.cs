namespace Reporting.Domain.Entities;

public sealed class ReportShortLinkClickEntity : IReportEntity
{
    public long Id { get; set; }
    public long LinkId { get; set; }
    public DateTime DayStartUtc { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public long Clicks { get; set; }
}
