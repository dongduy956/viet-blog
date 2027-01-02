using Contracts.Persistence;
using Contracts.Interfaces;
using Post.Domain.Entities;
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
        PostRevisions = new Repository<PostRevisionEntity>(context);
        PostSlugRedirects = new Repository<PostSlugRedirectEntity>(context);
        CommentLikes = new Repository<CommentLikeEntity>(context);
        CommentReports = new Repository<CommentReportEntity>(context);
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
    public IRepository<PostRevisionEntity> PostRevisions { get; }
    public IRepository<PostSlugRedirectEntity> PostSlugRedirects { get; }
    public IRepository<CommentLikeEntity> CommentLikes { get; }
    public IRepository<CommentReportEntity> CommentReports { get; }
}
