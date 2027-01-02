using Contracts.Interfaces;
using Post.Domain.Entities;

namespace Post.Domain.Interfaces;

public interface IPostUnitOfWork : IUnitOfWork
{
    IPostRepository Posts { get; }
    ICategoryRepository Categories { get; }
    ITagRepository Tags { get; }
    ICommentRepository Comments { get; }
    ISeriesRepository Series { get; }
    ISavedPostRepository SavedPosts { get; }
    IPostViewRepository PostViews { get; }
    IShortLinkRepository ShortLinks { get; }
    IImportBatchReceiptRepository ImportBatchReceipts { get; }
    IRepository<PostRevisionEntity> PostRevisions { get; }
    IRepository<PostSlugRedirectEntity> PostSlugRedirects { get; }
    IRepository<CommentLikeEntity> CommentLikes { get; }
    IRepository<CommentReportEntity> CommentReports { get; }
}
