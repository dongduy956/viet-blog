namespace Contracts.Persistence;

public sealed class ImportBatchReceiptEntity
{
    public long JobId { get; set; }
    public int BatchIndex { get; set; }
    public string ResourceType { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string ResultJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
