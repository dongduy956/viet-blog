using Contracts.Persistence;
using Contracts.Interfaces;
using Post.Domain.Interfaces;

namespace Post.Infrastructure.Persistence;

public class PostUnitOfWork : UnitOfWork<PostDbContext>, IPostUnitOfWork
{
    public PostUnitOfWork(
        PostDbContext context,
        IPostRepository posts,
        ICategoryRepository categories,
        ITagRepository tags,
        ICommentRepository comments,
        ISeriesRepository series,
        ISavedPostRepository savedPosts,
        IPostViewRepository postViews,
        IShortLinkRepository shortLinks,
        IImportBatchReceiptRepository importBatchReceipts)
        : base(context)
    {
        Posts = posts;
        Categories = categories;
        Tags = tags;
        Comments = comments;
        Series = series;
        SavedPosts = savedPosts;
        PostViews = postViews;
        ShortLinks = shortLinks;
        ImportBatchReceipts = importBatchReceipts;
    }

    public IPostRepository Posts { get; }
    public ICategoryRepository Categories { get; }
    public ITagRepository Tags { get; }
    public ICommentRepository Comments { get; }
    public ISeriesRepository Series { get; }
    public ISavedPostRepository SavedPosts { get; }
    public IPostViewRepository PostViews { get; }
    public IShortLinkRepository ShortLinks { get; }
    public IImportBatchReceiptRepository ImportBatchReceipts { get; }
}
