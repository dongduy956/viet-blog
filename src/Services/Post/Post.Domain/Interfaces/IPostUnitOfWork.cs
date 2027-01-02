using Contracts.Interfaces;
using Post.Domain.Interfaces;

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
}
