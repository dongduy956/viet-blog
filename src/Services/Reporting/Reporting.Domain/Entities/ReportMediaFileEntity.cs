namespace Reporting.Domain.Entities;

public sealed class ReportMediaFileEntity : IReportEntity
{
    public long Id { get; set; }
    public string MimeType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string? AltText { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? EntityUpdatedAt { get; set; }
}
