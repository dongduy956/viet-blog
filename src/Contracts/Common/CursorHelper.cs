namespace Contracts.Common;

public static class CursorHelper
{
    public static string Encode<T>(T payload) where T : class
    {
        using var ms = new MemoryStream();
        ProtoBuf.Serializer.Serialize(ms, payload);
        return Convert.ToBase64String(ms.ToArray());
    }

    public static T Decode<T>(string cursor) where T : class
    {
        var bytes = Convert.FromBase64String(cursor);
        using var ms = new MemoryStream(bytes);
        return ProtoBuf.Serializer.Deserialize<T>(ms);
    }
}
