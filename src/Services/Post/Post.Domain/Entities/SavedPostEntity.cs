namespace Post.Domain.Entities;

public class SavedPostEntity
{
    public long UserId { get; set; }
    public long PostId { get; set; }
    public DateTime SavedAt { get; set; }

    public PostEntity Post { get; set; } = null!;
}
