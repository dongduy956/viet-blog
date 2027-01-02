namespace Post.Domain.Entities;

public class CommentEntity
{
    public long Id { get; set; }
    public long PostId { get; set; }
    public long? ParentId { get; set; }
    // The direct target when a reply is displayed under the thread root.
    public long? ReplyToId { get; set; }
    public long? UserId { get; set; }
    public string? AuthorName { get; set; }
    public string? AuthorEmail { get; set; }
    public string? AuthorWebsite { get; set; }
    public string Content { get; set; } = string.Empty;
    public string Status { get; set; } = "pending";
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? EditedAt { get; set; }
    /// <summary>When the people concerned were told about this comment.</summary>
    public DateTime? NotifiedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    public PostEntity Post { get; set; } = null!;
    public CommentEntity? Parent { get; set; }
    public ICollection<CommentEntity> Children { get; set; } = [];
    public ICollection<CommentLikeEntity> Likes { get; set; } = [];
    public ICollection<CommentReportEntity> Reports { get; set; } = [];
}
