namespace Reporting.Domain.Entities;

public sealed class ReportPostEntity : IReportEntity
{
    public long Id { get; set; }
    public long AuthorId { get; set; }
    public long? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public long ViewCount { get; set; }
    public int SaveCount { get; set; }
    public int ViewerCount { get; set; }
    public int ReadingTimeMinutes { get; set; }
    public bool IsFeatured { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime EntityUpdatedAt { get; set; }
    public string CategoryIdsJson { get; set; } = "[]";
    public string CategorySlugsJson { get; set; } = "[]";
    public string TagIdsJson { get; set; } = "[]";
    public string AllTagIdsJson { get; set; } = "[]";
    public string TagNamesJson { get; set; } = "[]";
    public string TagSlugsJson { get; set; } = "[]";
    public string SeriesIdsJson { get; set; } = "[]";
    public string AllSeriesIdsJson { get; set; } = "[]";
    public string SeriesTitlesJson { get; set; } = "[]";
    public string SavedByJson { get; set; } = "[]";
    public string ViewedByJson { get; set; } = "[]";
}
