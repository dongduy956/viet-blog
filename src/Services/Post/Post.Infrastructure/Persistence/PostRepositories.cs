using Contracts.Persistence;
using Contracts.Common;
using Contracts.Interfaces;
using Post.Domain.Entities;
using Post.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PostEntity = Post.Domain.Entities.PostEntity;

namespace Post.Infrastructure.Persistence;

public sealed class ImportBatchReceiptRepository(PostDbContext context) : IImportBatchReceiptRepository
{
    public Task<ImportBatchReceiptEntity?> FindAsync(
        long jobId,
        int batchIndex,
        string resourceType,
        CancellationToken cancellationToken = default) =>
        context.ImportBatchReceipts.AsNoTracking().SingleOrDefaultAsync(receipt =>
            receipt.JobId == jobId &&
            receipt.BatchIndex == batchIndex &&
            receipt.ResourceType == resourceType,
            cancellationToken);

    public async Task AddAsync(
        ImportBatchReceiptEntity receipt,
        CancellationToken cancellationToken = default) =>
        await context.ImportBatchReceipts.AddAsync(receipt, cancellationToken);
}

public class PostRepository : Repository<PostEntity>, IPostRepository
{
    public PostRepository(PostDbContext context) : base(context) { }

    public async Task<PostEntity?> GetBySlugAsync(string slug, CancellationToken ct = default)
        => await DbSet.Include(p => p.Tags).FirstOrDefaultAsync(p => p.Slug == slug, ct);

    public async Task<(List<PostEntity> Posts, long TotalCount)> ListAsync(
        int page, int pageSize, string? status, long? categoryId, long? authorId, CancellationToken ct = default)
    {
        var query = DbSet.Include(p => p.Tags).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(p => p.Status == status);
        if (categoryId.HasValue && categoryId > 0) query = query.Where(p => p.CategoryId == categoryId);
        if (authorId.HasValue && authorId > 0) query = query.Where(p => p.AuthorId == authorId);

        var total = await query.LongCountAsync(ct);
        var posts = await query.OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (posts, total);
    }
}

public class CategoryRepository : Repository<CategoryEntity>, ICategoryRepository
{
    public CategoryRepository(PostDbContext context) : base(context) { }

    public new async Task<List<CategoryEntity>> GetAllAsync(CancellationToken ct = default)
        => await DbSet.Where(c => c.IsActive).OrderBy(c => c.SortOrder).ToListAsync(ct);

    public async Task<bool> IsSlugTakenAsync(string slug, CancellationToken ct = default)
        => await DbSet.AnyAsync(c => c.Slug == slug && c.DeletedAt == null, ct);

    public async Task<bool> IsNameTakenAsync(string name, CancellationToken ct = default)
        => await DbSet.AnyAsync(c => c.Name == name && c.DeletedAt == null, ct);
}

public class TagRepository : Repository<TagEntity>, ITagRepository
{
    public TagRepository(PostDbContext context) : base(context) { }

    public new async Task<List<TagEntity>> GetAllAsync(CancellationToken ct = default)
        => await DbSet.Where(t => t.IsActive).OrderBy(t => t.Name).ToListAsync(ct);

    public async Task<bool> IsSlugTakenAsync(string slug, CancellationToken ct = default)
        => await DbSet.AnyAsync(t => t.Slug == slug && t.DeletedAt == null, ct);

    public async Task<bool> IsNameTakenAsync(string name, CancellationToken ct = default)
        => await DbSet.AnyAsync(t => t.Name == name && t.DeletedAt == null, ct);
}

public class CommentRepository : Repository<CommentEntity>, ICommentRepository
{
    public CommentRepository(PostDbContext context) : base(context) { }

    public async Task<(List<CommentEntity> Comments, long TotalCount)> ListByPostAsync(
        long postId, string? before, string? after, int limit, bool newestFirst, bool threaded,
        CancellationToken ct = default)
    {
        var query = DbSet.Where(c => c.PostId == postId && c.Status == "approved");
        var total = await query.LongCountAsync(ct);
        // A removed comment stays in the list as long as it has replies, or they would disappear with it.
        if (threaded)
            query = DbSet.IgnoreQueryFilters().Where(comment =>
                comment.PostId == postId && comment.ParentId == null &&
                (comment.Status == "approved" && comment.DeletedAt == null ||
                 comment.Children.Any(reply => reply.Status == "approved" && reply.DeletedAt == null)));
        var cursor = !string.IsNullOrEmpty(after) ? after : before;
        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CursorPayload>(cursor);
            var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);
            query = !string.IsNullOrEmpty(after)
                ? query.Where(comment => comment.CreatedAt > createdAt ||
                    comment.CreatedAt == createdAt && comment.Id > payload.LastId)
                : query.Where(comment => comment.CreatedAt < createdAt ||
                    comment.CreatedAt == createdAt && comment.Id < payload.LastId);
        }
        var ordered = !string.IsNullOrEmpty(before) || newestFirst && string.IsNullOrEmpty(after)
            ? query.OrderByDescending(comment => comment.CreatedAt).ThenByDescending(comment => comment.Id)
            : query.OrderBy(comment => comment.CreatedAt).ThenBy(comment => comment.Id);
        var comments = await ordered.Take(limit + 1).ToListAsync(ct);
        return (comments, total);
    }
}

public class SeriesRepository : Repository<SeriesEntity>, ISeriesRepository
{
    public SeriesRepository(PostDbContext context) : base(context) { }

    public async Task<bool> IsSlugTakenAsync(string slug, CancellationToken ct = default)
        => await DbSet.AnyAsync(s => s.Slug == slug && s.DeletedAt == null, ct);
}

public class SavedPostRepository : Repository<SavedPostEntity>, ISavedPostRepository
{
    public SavedPostRepository(PostDbContext context) : base(context) { }
}

public class PostViewRepository : Repository<PostViewEntity>, IPostViewRepository
{
    public PostViewRepository(PostDbContext context) : base(context) { }
}

public class ShortLinkRepository(PostDbContext context) : Repository<ShortLinkEntity>(context), IShortLinkRepository
{
    private const int MaxFailedUnlocks = 20;
    private static readonly TimeSpan UnlockWindow = TimeSpan.FromMinutes(15);

    public IQueryable<ShortLinkClickEntity> Clicks => context.ShortLinkClicks;

    // One statement, so that the total and the daily figures cannot drift apart.
    public Task RecordClickAsync(long id, DateOnly day, string source, string device, DateTime at,
        CancellationToken cancellationToken = default) =>
        context.Database.ExecuteSqlAsync($"""
            WITH opened AS (
                UPDATE short_links SET click_count = click_count + 1, last_clicked_at = {at}
                WHERE id = {id} RETURNING id
            )
            INSERT INTO short_link_clicks (link_id, day, source, device, clicks)
            SELECT id, {day}, {source}, {device}, 1 FROM opened
            ON CONFLICT (link_id, day, source, device) DO UPDATE SET clicks = short_link_clicks.clicks + 1
            """, cancellationToken);

    public async Task<bool> ReserveUnlockAsync(long id, DateTime now, CancellationToken cancellationToken = default)
    {
        var start = now - UnlockWindow;
        return await DbSet
            .Where(link => link.Id == id &&
                (link.FailedUnlocksSince == null || link.FailedUnlocksSince <= start || link.FailedUnlocks < MaxFailedUnlocks))
            .ExecuteUpdateAsync(link => link
                .SetProperty(item => item.FailedUnlocks, item =>
                    item.FailedUnlocksSince == null || item.FailedUnlocksSince <= start ? 1 : item.FailedUnlocks + 1)
                .SetProperty(item => item.FailedUnlocksSince, item =>
                    item.FailedUnlocksSince == null || item.FailedUnlocksSince <= start ? now : item.FailedUnlocksSince),
                cancellationToken) > 0;
    }

    public Task ReleaseUnlockAsync(long id, CancellationToken cancellationToken = default) =>
        DbSet.Where(link => link.Id == id && link.FailedUnlocks > 0).ExecuteUpdateAsync(link => link
            .SetProperty(item => item.FailedUnlocks, item => item.FailedUnlocks - 1), cancellationToken);

    public async Task<bool> TryAddAsync(ShortLinkEntity link, CancellationToken cancellationToken = default)
    {
        DbSet.Add(link);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            context.Entry(link).State = EntityState.Detached;
            return false;
        }
    }
}

