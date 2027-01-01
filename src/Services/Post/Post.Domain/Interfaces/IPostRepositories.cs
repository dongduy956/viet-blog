using Contracts.Interfaces;
using Post.Domain.Entities;

namespace Post.Domain.Interfaces;

public interface IPostRepository : IRepository<global::Post.Domain.Entities.PostEntity>
{
    Task<global::Post.Domain.Entities.PostEntity?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<(List<global::Post.Domain.Entities.PostEntity> Posts, long TotalCount)> ListAsync(
        int page, int pageSize, string? status, long? categoryId, long? authorId,
        CancellationToken cancellationToken = default);
}

public interface ICategoryRepository : IRepository<CategoryEntity>
{
    new Task<List<CategoryEntity>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<bool> IsSlugTakenAsync(string slug, CancellationToken cancellationToken = default);
    Task<bool> IsNameTakenAsync(string name, CancellationToken cancellationToken = default);
}

public interface ITagRepository : IRepository<TagEntity>
{
    new Task<List<TagEntity>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<bool> IsSlugTakenAsync(string slug, CancellationToken cancellationToken = default);
    Task<bool> IsNameTakenAsync(string name, CancellationToken cancellationToken = default);
}

public interface ICommentRepository : IRepository<CommentEntity>
{
    Task<(List<CommentEntity> Comments, long TotalCount)> ListByPostAsync(
        long postId, string? before, string? after, int limit, bool newestFirst, CancellationToken cancellationToken = default);
}

public interface ISeriesRepository : IRepository<SeriesEntity>
{
    Task<bool> IsSlugTakenAsync(string slug, CancellationToken cancellationToken = default);
}

public interface ISavedPostRepository : IRepository<SavedPostEntity>
{
}

public interface IPostViewRepository : IRepository<PostViewEntity>
{
}

