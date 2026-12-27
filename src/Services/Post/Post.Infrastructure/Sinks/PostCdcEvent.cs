namespace Post.Infrastructure.Sinks;

public sealed class PostCdcEvent
{
    public long PostId { get; init; }
    public long? CategoryId { get; init; }
    public long? TagId { get; init; }
    public long? SeriesId { get; init; }
    public bool IsDeleted { get; init; }
}
