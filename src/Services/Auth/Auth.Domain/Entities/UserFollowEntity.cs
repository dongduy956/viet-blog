namespace Auth.Domain.Entities;

public class UserFollowEntity
{
    public long FollowerId { get; set; }
    public long FollowingId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? NotifiedAt { get; set; }

    public UserEntity Follower { get; set; } = null!;
    public UserEntity Following { get; set; } = null!;
}
