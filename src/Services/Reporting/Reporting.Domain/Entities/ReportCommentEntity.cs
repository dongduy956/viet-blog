namespace Reporting.Domain.Entities;

public sealed class ReportCommentEntity : IReportEntity
{
    public long Id { get; set; }
    public long PostId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime EntityUpdatedAt { get; set; }
}
