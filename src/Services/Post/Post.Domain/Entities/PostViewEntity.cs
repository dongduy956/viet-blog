namespace Post.Domain.Entities;

public class PostViewEntity
{
    public long Id { get; set; }
    public long PostId { get; set; }
    public long? ViewerId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? Referrer { get; set; }
    public DateTime ViewedAt { get; set; }
    public int ReadingProgress { get; set; }

    public PostEntity Post { get; set; } = null!;
}
