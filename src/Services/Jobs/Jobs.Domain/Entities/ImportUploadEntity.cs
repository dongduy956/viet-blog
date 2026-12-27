namespace Jobs.Domain.Entities;

public enum ImportUploadStatus
{
    Created,
    Uploaded,
    Sealed
}

public sealed class ImportUploadEntity
{
    public long Id { get; set; }
    public long RequestedBy { get; set; }
    public string ResourceType { get; set; } = string.Empty;
    public string Format { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string PartialFileKey { get; set; } = string.Empty;
    public string? FileKey { get; set; }
    public long DeclaredSize { get; set; }
    public long UploadedSize { get; set; }
    public string? Sha256 { get; set; }
    public long? JobId { get; set; }
    public ImportUploadStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SealedAt { get; set; }
}
