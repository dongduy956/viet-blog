namespace Post.Domain.Entities;

/// <summary>An address a post had before its slug was changed.</summary>
public class PostSlugRedirectEntity
{
    public string Slug { get; set; } = string.Empty;
    public long PostId { get; set; }
    public DateTime CreatedAt { get; set; }
    public PostEntity Post { get; set; } = null!;
}
