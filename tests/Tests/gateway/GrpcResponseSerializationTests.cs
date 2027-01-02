using System.Buffers.Binary;
using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Contracts.Protos.Media;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Contracts.Results;
using Gateway.Api;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Google.Protobuf.WellKnownTypes;
using Grpc.Net.Client;

namespace Tests;

public class GrpcResponseSerializationTests
{
    private static readonly FileDescriptor[] Contracts =
    [
        AuthReflection.Descriptor,
        PostReflection.Descriptor,
        MediaReflection.Descriptor,
        NotificationReflection.Descriptor,
        JobsReflection.Descriptor
    ];

    public static IEnumerable<object[]> UnaryMethods() => Contracts
        .SelectMany(contract => contract.Services)
        // Only the other services send entries to the audit log. The Gateway does not know it.
        .Where(service => service != AuditGrpcService.Descriptor)
        .SelectMany(service => service.Methods
            .Where(method => !method.IsServerStreaming && !method.IsClientStreaming)
            .Select(method => new object[] { ServiceName(service), method.Name }));

    [Theory]
    [MemberData(nameof(UnaryMethods))]
    public async Task Every_unary_rpc_preserves_numeric_types_in_the_api_response(string serviceName, string methodName)
    {
        var method = Contracts.SelectMany(contract => contract.Services)
            .Single(service => ServiceName(service) == serviceName)
            .Methods.Single(method => method.Name == methodName);
        var response = method.OutputType.Parser.ParseFrom(ByteString.Empty);
        PopulateMessage(response);

        var json = await DispatchAsync(serviceName, methodName, response);
        using var document = JsonDocument.Parse(
            ServiceResult.Success(JsonSerializer.Deserialize<JsonElement>(json)).ToJson());

        Assert.Equal(JsonValueKind.False, document.RootElement.GetProperty("hasError").ValueKind);
        Assert.Empty(document.RootElement.GetProperty("errors").EnumerateArray());
        AssertMessageTypes(document.RootElement.GetProperty("data"), response.Descriptor);
    }

    [Fact]
    public async Task Repeated_ids_preserve_negative_and_large_integer_values()
    {
        var response = new SavedPostIds();
        response.PostIds.Add([0, -1, 42, 9007199254740993, long.MinValue, long.MaxValue]);

        var json = await DispatchAsync("post", "GetSavedPostIds", response);
        using var document = JsonDocument.Parse(json);
        var ids = document.RootElement.GetProperty("postIds").EnumerateArray().ToArray();

        Assert.All(ids, id => Assert.Equal(JsonValueKind.Number, id.ValueKind));
        Assert.Equal(response.PostIds, ids.Select(id => id.GetInt64()));
    }

    [Fact]
    public async Task Default_values_remain_omitted_and_empty_responses_remain_objects()
    {
        var json = await DispatchAsync("media", "UploadFile", new UploadedFile());
        using var document = JsonDocument.Parse(json);

        Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
        Assert.Empty(document.RootElement.EnumerateObject());
    }

    [Fact]
    public void Service_result_preserves_the_legacy_success_envelope()
    {
        using var document = JsonDocument.Parse(ServiceResult.Success(new { id = 42L }).ToJson());

        Assert.Equal(42, document.RootElement.GetProperty("data").GetProperty("id").GetInt64());
        Assert.False(document.RootElement.GetProperty("hasError").GetBoolean());
        Assert.Empty(document.RootElement.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public void Service_result_preserves_the_legacy_failure_envelope()
    {
        using var document = JsonDocument.Parse(ServiceResult<object?>
            .Failure(ServiceError.NotFound("Role not found", "role_not_found"))
            .ToJson());

        Assert.False(document.RootElement.TryGetProperty("data", out _));
        Assert.True(document.RootElement.GetProperty("hasError").GetBoolean());
        Assert.Equal(["Role not found"], document.RootElement.GetProperty("errors")
            .EnumerateArray().Select(error => error.GetString()));
    }

    private static string ServiceName(ServiceDescriptor service) =>
        service.Name.Replace("GrpcService", string.Empty, StringComparison.Ordinal).ToLowerInvariant();

    private static void PopulateMessage(IMessage message)
    {
        foreach (var field in message.Descriptor.Fields.InFieldNumberOrder())
        {
            if (HoldsItsOwnType(field)) continue;
            if (field.IsMap)
            {
                ((IDictionary)field.Accessor.GetValue(message)).Add(
                    SampleValue(field.MessageType.FindFieldByNumber(1)),
                    SampleValue(field.MessageType.FindFieldByNumber(2)));
                continue;
            }

            var value = SampleValue(field);
            if (field.IsRepeated)
                ((IList)field.Accessor.GetValue(message)).Add(value);
            else
                field.Accessor.SetValue(message, value);
        }
    }

    // Replies are comments too: filling them would never end, so they stay empty.
    private static bool HoldsItsOwnType(FieldDescriptor field) =>
        field.FieldType == FieldType.Message && field.MessageType == field.ContainingType;

    private static object SampleValue(FieldDescriptor field) => field.FieldType switch
    {
        FieldType.Int64 or FieldType.SInt64 or FieldType.SFixed64 => 42L,
        FieldType.UInt64 or FieldType.Fixed64 => 42UL,
        FieldType.Int32 or FieldType.SInt32 or FieldType.SFixed32 => 7,
        FieldType.UInt32 or FieldType.Fixed32 => 7U,
        FieldType.Float => 1.25F,
        FieldType.Double => 1.25D,
        FieldType.Bool => true,
        FieldType.String => "00123",
        FieldType.Bytes => ByteString.CopyFrom([1, 2, 3]),
        FieldType.Message => SampleMessage(field.MessageType),
        _ => throw new InvalidOperationException($"Unsupported test field: {field.FullName}")
    };

    private static IMessage SampleMessage(MessageDescriptor descriptor)
    {
        if (descriptor == Timestamp.Descriptor)
            return Timestamp.FromDateTime(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var message = descriptor.Parser.ParseFrom(ByteString.Empty);
        PopulateMessage(message);
        return message;
    }

    private static void AssertMessageTypes(JsonElement json, MessageDescriptor descriptor)
    {
        Assert.Equal(JsonValueKind.Object, json.ValueKind);
        foreach (var field in descriptor.Fields.InFieldNumberOrder())
        {
            if (field.Name == "result" || HoldsItsOwnType(field))
            {
                Assert.False(json.TryGetProperty(field.JsonName, out _));
                continue;
            }

            var value = json.GetProperty(field.JsonName);
            if (field.IsMap)
            {
                // JSON object keys are always strings, so only the value keeps its type.
                var entry = Assert.Single(value.EnumerateObject());
                Assert.Equal(SampleValue(field.MessageType.FindFieldByNumber(1)).ToString(), entry.Name);
                AssertValueType(entry.Value, field.MessageType.FindFieldByNumber(2));
            }
            else if (field.IsRepeated)
            {
                Assert.Equal(JsonValueKind.Array, value.ValueKind);
                Assert.Single(value.EnumerateArray());
                foreach (var item in value.EnumerateArray())
                    AssertValueType(item, field);
            }
            else
            {
                AssertValueType(value, field);
            }
        }
    }

    private static void AssertValueType(JsonElement json, FieldDescriptor field)
    {
        switch (field.FieldType)
        {
            case FieldType.Message when field.MessageType == Timestamp.Descriptor:
                Assert.Equal("2026-01-01T00:00:00Z", json.GetString());
                break;
            case FieldType.Message:
                AssertMessageTypes(json, field.MessageType);
                break;
            case FieldType.String:
                Assert.Equal("00123", json.GetString());
                break;
            case FieldType.Bytes:
                Assert.Equal("AQID", json.GetString());
                break;
            case FieldType.Bool:
                Assert.True(json.GetBoolean());
                break;
            default:
                Assert.True(json.ValueKind == JsonValueKind.Number,
                    $"{field.FullName} must be a JSON number, not {json.ValueKind}: {json.GetRawText()}");
                Assert.Equal(Convert.ToDouble(SampleValue(field)), json.GetDouble());
                break;
        }
    }

    private static async Task<string> DispatchAsync(string serviceName, string methodName, IMessage response)
    {
        using var httpClient = new HttpClient(new GrpcResponseHandler(response));
        using var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions { HttpClient = httpClient });
        return (await new GrpcDispatcher().DispatchAsync(channel, serviceName, methodName, [])).Json;
    }

    private sealed class GrpcResponseHandler(IMessage message) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var bytes = message.ToByteArray();
            var payload = new byte[bytes.Length + 5];
            BinaryPrimitives.WriteInt32BigEndian(payload.AsSpan(1, 4), bytes.Length);
            bytes.CopyTo(payload, 5);

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent(payload)
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
            response.TrailingHeaders.Add("grpc-status", "0");
            return Task.FromResult(response);
        }
    }
}
