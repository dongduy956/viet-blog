namespace Post.Domain.Entities;

public class CommentReportEntity
{
    public long CommentId { get; set; }
    public long UserId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public CommentEntity Comment { get; set; } = null!;
}
