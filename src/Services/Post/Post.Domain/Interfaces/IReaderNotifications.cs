namespace Post.Domain.Interfaces;

public interface IFollowerDirectory
{
    IAsyncEnumerable<IReadOnlyList<long>> GetFollowerIdsAsync(long authorId, CancellationToken cancellationToken = default);
}
