using Microsoft.EntityFrameworkCore;
using Media.Domain.Interfaces;
using Media.Domain.Entities;
using Contracts.Persistence;
using Contracts.Common;

namespace Media.Infrastructure.Persistence;

public class MediaFileRepository : Repository<MediaFileEntity>, IMediaFileRepository
{
    public MediaFileRepository(MediaDbContext context) : base(context) { }

    public async Task<(List<MediaFileEntity> Files, long TotalCount)> ListAsync(
        string? before,
        string? after,
        int limit,
        string? search,
        string? mimeType,
        long? uploaderId,
        bool largestFirst = false,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(file =>
                EF.Functions.ILike(file.FileName, pattern) ||
                EF.Functions.ILike(file.OriginalFileName, pattern) ||
                file.AltText != null && EF.Functions.ILike(file.AltText, pattern) ||
                file.Caption != null && EF.Functions.ILike(file.Caption, pattern));
        }

        if (!string.IsNullOrWhiteSpace(mimeType))
            query = query.Where(file => file.MimeType == mimeType.Trim());
        if (uploaderId is > 0)
            query = query.Where(file => file.UploaderId == uploaderId.Value);

        var totalCount = await query.LongCountAsync(cancellationToken);
        var cursor = !string.IsNullOrEmpty(after) ? after : before;
        if (!string.IsNullOrEmpty(cursor))
        {
            var payload = CursorHelper.Decode<CursorPayload>(cursor);
            var createdAt = new DateTime(payload.CreatedAtTicks, DateTimeKind.Utc);
            query = !string.IsNullOrEmpty(after)
                ? query.Where(file => file.CreatedAt < createdAt ||
                    file.CreatedAt == createdAt && file.Id < payload.LastId)
                : query.Where(file => file.CreatedAt > createdAt ||
                    file.CreatedAt == createdAt && file.Id > payload.LastId);
        }

        var sorted = largestFirst
            ? query.OrderByDescending(file => file.FileSize)
            : query.OrderByDescending(file => file.CreatedAt);
        var files = await sorted
            .ThenByDescending(file => file.Id)
            .Take(limit + 1)
            .ToListAsync(cancellationToken);
        return (files, totalCount);
    }
}
