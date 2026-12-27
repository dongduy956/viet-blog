using System.Collections;
using System.Reflection;
using System.Text.Json;
using Gateway.Api;
using Google.Protobuf;
using Google.Protobuf.Collections;
using Google.Protobuf.WellKnownTypes;

namespace Tests;

public class GrpcDispatcherConversionTests
{
    [Fact]
    public void Avatar_data_url_decodes_to_binary_content()
    {
        using var document = JsonDocument.Parse("\"data:image/png;base64,AQID\"");

        var converted = (ByteString)ConvertValueMethod.Invoke(null, [document.RootElement, typeof(ByteString)])!;

        Assert.Equal(new byte[] { 1, 2, 3 }, converted.ToByteArray());
    }
    private static readonly MethodInfo ConvertValueMethod = typeof(GrpcDispatcher)
        .GetMethod("ConvertValue", BindingFlags.NonPublic | BindingFlags.Static)!;

    [Theory]
    [InlineData("[1,2,3]", new long[] { 1, 2, 3 })]
    [InlineData("[\"1\",\"2\"]", new long[] { 1, 2 })]
    [InlineData("1, 2, 3", new long[] { 1, 2, 3 })]
    [InlineData("42", new long[] { 42 })]
    public void Repeated_ids_accept_json_and_comma_separated_values(string input, long[] expected)
    {
        var converted = (IEnumerable)ConvertValueMethod.Invoke(null, [input, typeof(RepeatedField<long>)])!;

        Assert.Equal(expected, converted.Cast<long>());
    }

    [Theory]
    [InlineData("[1,2,3")]
    [InlineData("1,invalid,3")]
    [InlineData("1,9223372036854775808,3")]
    public void Invalid_repeated_ids_do_not_produce_partial_lists(string input)
    {
        Assert.Null(ConvertValueMethod.Invoke(null, [input, typeof(RepeatedField<long>)]));
    }

    [Theory]
    [InlineData("2026-01-01T00:00:00Z")]
    [InlineData("2026-01-01T07:00:00+07:00")]
    [InlineData("2026-01-01T00:00:00")]
    public void Timestamp_strings_are_normalized_to_utc(string input)
    {
        var expected = Timestamp.FromDateTime(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal(expected, ConvertValueMethod.Invoke(null, [input, typeof(Timestamp)]));
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(input));
        Assert.Equal(expected, ConvertValueMethod.Invoke(null, [document.RootElement, typeof(Timestamp)]));
    }

    [Fact]
    public void Timestamp_objects_preserve_seconds_and_nanos()
    {
        using var document = JsonDocument.Parse("{\"seconds\":1767225600,\"nanos\":123456789}");

        var converted = ConvertValueMethod.Invoke(null, [document.RootElement, typeof(Timestamp)]);

        Assert.Equal(new Timestamp { Seconds = 1767225600, Nanos = 123456789 }, converted);
    }
}
