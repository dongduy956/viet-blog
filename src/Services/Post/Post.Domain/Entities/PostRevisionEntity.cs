namespace Post.Domain.Entities;

/// <summary>The text of a post as it was after one save.</summary>
public class PostRevisionEntity
{
    public long Id { get; set; }
    public long PostId { get; set; }
    public long? EditorId { get; set; }
    public int RevisionNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string Content { get; set; } = string.Empty;
    public string ContentType { get; set; } = "markdown";
    public string Status { get; set; } = "draft";
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
    public DateTime CreatedAt { get; set; }
    public PostEntity Post { get; set; } = null!;
}
