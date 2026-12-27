namespace Contracts.Common;

public static class CursorPagination
{
    public static CursorPageResult<T> ProcessPage<T>(
        List<T> items,
        int limit,
        bool hasAfter,
        bool hasBefore,
        Func<T, string> encodeCursor,
        bool reverse = false)
    {
        var endOfPage = items.Count <= limit;

        if (!endOfPage)
            items.RemoveAt(items.Count - 1);

        if (reverse) items.Reverse();

        var first = items.FirstOrDefault();
        var last = items.LastOrDefault();

        string? beforeCursor = null;
        string? afterCursor = null;

        if (hasAfter)
        {
            beforeCursor = first != null ? encodeCursor(first) : null;
            if (!endOfPage && last != null)
                afterCursor = encodeCursor(last);
        }
        else if (hasBefore)
        {
            afterCursor = last != null ? encodeCursor(last) : null;
            if (!endOfPage && first != null)
                beforeCursor = encodeCursor(first);
        }
        else
        {
            if (!endOfPage && last != null)
                afterCursor = encodeCursor(last);
        }

        return new CursorPageResult<T>(items, beforeCursor, afterCursor);
    }
}

public record CursorPageResult<T>(
    List<T> Items,
    string? BeforeCursor,
    string? AfterCursor
);

[ProtoBuf.ProtoContract]
public class CursorPayload
{
    [ProtoBuf.ProtoMember(1)]
    public long CreatedAtTicks { get; set; }

    [ProtoBuf.ProtoMember(2)]
    public long LastId { get; set; }
}
