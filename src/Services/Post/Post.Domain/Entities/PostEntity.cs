namespace Post.Domain.Entities;

public class PostEntity
{
    public long Id { get; set; }
    public long AuthorId { get; set; }
    public long? CategoryId { get; set; }
    public long? CoverMediaId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string Content { get; set; } = string.Empty;
    public string ContentType { get; set; } = "markdown";
    public string Status { get; set; } = "draft";
    public int ReadingTimeMinutes { get; set; } = 1;
    public long ViewCount { get; set; }
    public bool IsFeatured { get; set; }
    public string? SeoTitle { get; set; }
    public string? SeoDescription { get; set; }
    public string? SeoKeywords { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    /// <summary>When followers of the author were told that the post is online.</summary>
    public DateTime? NotifiedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    public CategoryEntity? Category { get; set; }
    public ICollection<TagEntity> Tags { get; set; } = [];
    public ICollection<CommentEntity> Comments { get; set; } = [];
    public ICollection<SeriesEntity> Series { get; set; } = [];
    public ICollection<SavedPostEntity> SavedByUsers { get; set; } = [];
    public ICollection<PostViewEntity> Views { get; set; } = [];
    public ICollection<PostRevisionEntity> Revisions { get; set; } = [];
}
