namespace Post.Domain.Entities;

public class CommentLikeEntity
{
    public long CommentId { get; set; }
    public long UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? NotifiedAt { get; set; }
    public CommentEntity Comment { get; set; } = null!;
}
