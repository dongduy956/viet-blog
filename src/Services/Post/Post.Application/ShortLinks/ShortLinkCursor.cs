using Contracts.Common;
using ProtoBuf;

namespace Post.Application.ShortLinks;

/// <summary>Position in a list of links. It only fits the order it was made for.</summary>
[ProtoContract]
public sealed class ShortLinkCursor
{
    [ProtoMember(1)]
    public string Sort { get; set; } = string.Empty;

    /// <summary>Ticks of the creation time, or the number of visits.</summary>
    [ProtoMember(2)]
    public long Value { get; set; }

    [ProtoMember(3)]
    public long LastId { get; set; }

    public static bool TryDecode(string text, string sort, out ShortLinkCursor? cursor)
    {
        cursor = null;
        try
        {
            cursor = CursorHelper.Decode<ShortLinkCursor>(text);
        }
        catch (Exception)
        {
            return false;
        }
        return cursor.Sort == sort && cursor.Value >= 0 && cursor.Value <= DateTime.MaxValue.Ticks;
    }
}
