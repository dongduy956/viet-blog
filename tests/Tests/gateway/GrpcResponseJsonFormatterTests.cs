using System.Text.Json;
using Gateway.Api;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Tests.Gateway.Protos;

namespace Tests;

public class GrpcResponseJsonFormatterTests
{
    [Fact]
    public void All_integer_encodings_nested_messages_maps_and_wrappers_are_json_numbers()
    {
        var response = new NumericResponseFixture
        {
            Signed = long.MinValue,
            Zigzag = -9007199254740993,
            FixedSigned = long.MaxValue,
            Unsigned = ulong.MaxValue,
            FixedUnsigned = ulong.MaxValue,
            OptionalSigned = 0,
            SignedWrapper = long.MinValue,
            UnsignedWrapper = ulong.MaxValue,
            ZeroWrapper = 0,
            SelectedId = 0,
            Child = new NumericChildFixture { Count = long.MinValue },
            CustomJson = new NumericChildFixture { Count = 42 },
            Attempts = 7,
            Fraction = 1.25,
            Ratio = 0.5F
        };
        response.Ids.Add([0, -1, 9007199254740993, long.MinValue, long.MaxValue]);
        response.UnsignedIds.Add([0UL, ulong.MaxValue]);
        response.Counters.Add("007", long.MaxValue);
        response.NestedMap.Add(long.MaxValue, new NumericChildFixture { Count = 42 });
        response.NumericKeys.Add(123, 7);
        response.Children.Add(new NumericChildFixture { Count = 42 });
        response.Counts.Add([0, 7]);

        using var document = Format(response);
        var json = document.RootElement;

        Assert.Equal(long.MinValue, json.GetProperty("signed").GetInt64());
        Assert.Equal(-9007199254740993, json.GetProperty("zigzag").GetInt64());
        Assert.Equal(long.MaxValue, json.GetProperty("fixedSigned").GetInt64());
        Assert.Equal(ulong.MaxValue, json.GetProperty("unsigned").GetUInt64());
        Assert.Equal(ulong.MaxValue, json.GetProperty("fixedUnsigned").GetUInt64());
        Assert.Equal(0, json.GetProperty("optionalSigned").GetInt64());
        Assert.Equal(long.MinValue, json.GetProperty("signedWrapper").GetInt64());
        Assert.Equal(ulong.MaxValue, json.GetProperty("unsignedWrapper").GetUInt64());
        Assert.Equal(0, json.GetProperty("zeroWrapper").GetInt64());
        Assert.Equal(0, json.GetProperty("selectedId").GetInt64());
        Assert.Equal(long.MinValue, json.GetProperty("child").GetProperty("count").GetInt64());
        Assert.Equal(42, json.GetProperty("customJsonChild").GetProperty("count").GetInt64());
        Assert.Equal(response.Ids, json.GetProperty("ids").EnumerateArray().Select(value => value.GetInt64()));
        Assert.Equal(response.UnsignedIds, json.GetProperty("unsignedIds").EnumerateArray().Select(value => value.GetUInt64()));
        Assert.Equal(long.MaxValue, json.GetProperty("counters").GetProperty("007").GetInt64());
        Assert.Equal(42, json.GetProperty("nestedMap").GetProperty("9223372036854775807").GetProperty("count").GetInt64());
        Assert.Equal(7, json.GetProperty("numericKeys").GetProperty("123").GetInt32());
        Assert.Equal(42, json.GetProperty("children")[0].GetProperty("count").GetInt64());
        Assert.Equal(response.Counts, json.GetProperty("counts").EnumerateArray().Select(value => value.GetInt32()));
        Assert.Equal(7, json.GetProperty("attempts").GetInt32());
        Assert.Equal(1.25, json.GetProperty("fraction").GetDouble());
        Assert.Equal(0.5F, json.GetProperty("ratio").GetSingle());
        Assert.False(json.TryGetProperty("absentSigned", out _));
        Assert.False(json.TryGetProperty("selectedText", out _));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    [InlineData(9007199254740993L)]
    public void Signed_wrappers_preserve_integer_values(long value)
    {
        using var document = Format(new Int64Value { Value = value });

        Assert.Equal(JsonValueKind.Number, document.RootElement.ValueKind);
        Assert.Equal(value, document.RootElement.GetInt64());
    }

    [Theory]
    [InlineData(0UL)]
    [InlineData(42UL)]
    [InlineData(ulong.MaxValue)]
    [InlineData(9007199254740993UL)]
    public void Unsigned_wrappers_preserve_integer_values(ulong value)
    {
        using var document = Format(new UInt64Value { Value = value });

        Assert.Equal(JsonValueKind.Number, document.RootElement.ValueKind);
        Assert.Equal(value, document.RootElement.GetUInt64());
    }

    [Fact]
    public void Strings_bytes_enums_dates_and_special_floats_keep_their_json_representation()
    {
        var response = new NumericResponseFixture
        {
            Id = "00123",
            Payload = ByteString.CopyFrom([1, 2, 3]),
            Enabled = true,
            Status = (FixtureStatus)1,
            Fraction = double.PositiveInfinity,
            Ratio = float.NaN,
            CreatedAt = new Timestamp { Seconds = 1767225600, Nanos = 123456789 },
            Elapsed = new Duration { Seconds = 1, Nanos = 500000000 },
            Settings = JsonParser.Default.Parse<Struct>("""{"id":"123","fields":{"numberValue":"456"},"nested":["789",42,null]}""")
        };
        response.Codes.Add(["007", "123"]);

        using var document = Format(response);
        var json = document.RootElement;

        Assert.Equal("00123", json.GetProperty("id").GetString());
        Assert.Equal("AQID", json.GetProperty("payload").GetString());
        Assert.True(json.GetProperty("enabled").GetBoolean());
        Assert.Equal("FIXTURE_STATUS_ACTIVE", json.GetProperty("status").GetString());
        Assert.Equal("Infinity", json.GetProperty("fraction").GetString());
        Assert.Equal("NaN", json.GetProperty("ratio").GetString());
        Assert.Equal("2026-01-01T00:00:00.123456789Z", json.GetProperty("createdAt").GetString());
        Assert.Equal("1.500s", json.GetProperty("elapsed").GetString());
        Assert.Equal(response.Codes, json.GetProperty("codes").EnumerateArray().Select(value => value.GetString()!));
        using var settings = JsonDocument.Parse(JsonFormatter.Default.Format(response.Settings));
        Assert.True(JsonElement.DeepEquals(settings.RootElement, json.GetProperty("settings")));
    }

    [Fact]
    public void Other_well_known_types_keep_their_canonical_json()
    {
        IMessage[] messages =
        [
            new Timestamp { Seconds = 1767225600, Nanos = 123456789 },
            new Duration { Seconds = 1, Nanos = 500000000 },
            JsonParser.Default.Parse<Struct>("""{"id":"007","fields":{"numberValue":"123"}}"""),
            Value.ForString("123"),
            new ListValue { Values = { Value.ForString("007"), Value.ForNumber(42), Value.ForNull() } },
            new StringValue { Value = "123" },
            new BoolValue { Value = true },
            new Int32Value { Value = 42 },
            new DoubleValue { Value = double.PositiveInfinity }
        ];

        foreach (var message in messages)
        {
            using var expected = JsonDocument.Parse(JsonFormatter.Default.Format(message));
            using var actual = Format(message);
            Assert.True(JsonElement.DeepEquals(expected.RootElement, actual.RootElement));
        }
    }

    private static JsonDocument Format(IMessage message) =>
        JsonDocument.Parse(GrpcResponseJsonFormatter.Format(message));
}
