using System.Text.Json;
using Confluent.Kafka;

namespace Kafka.Sink;

public sealed class KafkaJsonDeserializer<T>(JsonSerializerOptions? options = null) : IDeserializer<T>
{
    public T Deserialize(ReadOnlySpan<byte> data, bool isNull, SerializationContext context)
    {
        if (isNull)
            return default!;

        return JsonSerializer.Deserialize<T>(data, options)!;
    }
}
