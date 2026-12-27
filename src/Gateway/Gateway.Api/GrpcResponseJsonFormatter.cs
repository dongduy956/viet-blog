using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Gateway.Api;

public static class GrpcResponseJsonFormatter
{
    public static string Format(IMessage message)
    {
        using var document = JsonDocument.Parse(JsonFormatter.Default.Format(message));
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
            WriteMessage(writer, document.RootElement, message.Descriptor);
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteMessage(Utf8JsonWriter writer, JsonElement json, MessageDescriptor descriptor)
    {
        if (descriptor.FullName == "google.protobuf.Int64Value")
        {
            writer.WriteNumberValue(long.Parse(json.GetString()!, CultureInfo.InvariantCulture));
            return;
        }
        if (descriptor.FullName == "google.protobuf.UInt64Value")
        {
            writer.WriteNumberValue(ulong.Parse(json.GetString()!, CultureInfo.InvariantCulture));
            return;
        }
        if (json.ValueKind != JsonValueKind.Object || descriptor.FullName is
            "google.protobuf.Struct" or "google.protobuf.Value" or "google.protobuf.ListValue")
        {
            json.WriteTo(writer);
            return;
        }

        writer.WriteStartObject();
        foreach (var property in json.EnumerateObject())
        {
            var field = descriptor.Fields.InFieldNumberOrder().FirstOrDefault(field => field.JsonName == property.Name);
            if (field?.Name == "result") continue;

            writer.WritePropertyName(property.Name);
            if (field == null)
                property.Value.WriteTo(writer);
            else
                WriteField(writer, property.Value, field);
        }
        writer.WriteEndObject();
    }

    private static void WriteField(Utf8JsonWriter writer, JsonElement json, FieldDescriptor field)
    {
        if (field.IsMap)
        {
            var valueField = field.MessageType.FindFieldByNumber(2);
            writer.WriteStartObject();
            foreach (var entry in json.EnumerateObject())
            {
                writer.WritePropertyName(entry.Name);
                WriteValue(writer, entry.Value, valueField);
            }
            writer.WriteEndObject();
        }
        else if (field.IsRepeated)
        {
            writer.WriteStartArray();
            foreach (var item in json.EnumerateArray())
                WriteValue(writer, item, field);
            writer.WriteEndArray();
        }
        else
        {
            WriteValue(writer, json, field);
        }
    }

    private static void WriteValue(Utf8JsonWriter writer, JsonElement json, FieldDescriptor field)
    {
        switch (field.FieldType)
        {
            case FieldType.Int64:
            case FieldType.SInt64:
            case FieldType.SFixed64:
                writer.WriteNumberValue(long.Parse(json.GetString()!, CultureInfo.InvariantCulture));
                break;
            case FieldType.UInt64:
            case FieldType.Fixed64:
                writer.WriteNumberValue(ulong.Parse(json.GetString()!, CultureInfo.InvariantCulture));
                break;
            case FieldType.Message:
                WriteMessage(writer, json, field.MessageType);
                break;
            default:
                json.WriteTo(writer);
                break;
        }
    }
}
