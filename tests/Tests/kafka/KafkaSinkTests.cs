using System.Reflection;
using System.Text;
using Avro.Generic;
using Kafka.Sink;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tests;

public class KafkaSinkContractTests
{
    [Fact]
    public void Derived_sink_only_implements_topics_and_consumer()
    {
        var abstractMembers = typeof(KafkaSink<,>)
            .GetMembers(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(member => member switch
            {
                MethodInfo method => method.IsAbstract && !method.IsSpecialName,
                PropertyInfo property => property.GetMethod?.IsAbstract == true,
                _ => false
            })
            .Select(member => member.Name)
            .Order()
            .ToArray();

        Assert.Equal(["ConsumeAsync", "TopicNames"], abstractMembers);
    }

    [Fact]
    public void Defaults_match_customer_library()
    {
        var sink = new TestSink(TestOptions());
        var producer = TestOptions().CreateProducerConfig();
        var consumer = TestOptions().CreateConsumerConfig();

        Assert.Equal(300, sink.BatchSize);
        Assert.Equal(CompressionType.Snappy, producer.CompressionType);
        Assert.Equal(100000000, producer.MessageMaxBytes);
        Assert.True(consumer.AllowAutoCreateTopics);
        Assert.Null(consumer.GroupId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Batch_size_must_be_positive(int batchSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TestSink(TestOptions(), batchSize));
    }

    [Fact]
    public void Json_deserializer_reads_payload_and_handles_null()
    {
        var deserializer = new KafkaJsonDeserializer<TestPayload>();
        var result = deserializer.Deserialize(
            Encoding.UTF8.GetBytes("{\"Name\":\"role\"}"),
            false,
            new SerializationContext(MessageComponentType.Value, "roles"));

        Assert.Equal("role", result.Name);
        Assert.Null(deserializer.Deserialize(
            ReadOnlySpan<byte>.Empty,
            true,
            new SerializationContext(MessageComponentType.Value, "roles")));
    }

    [Fact]
    public void Registration_matches_customer_library()
    {
        var services = new ServiceCollection();
        services.AddKafkaSinkServices<TestSink, string, string>();
        services.AddDbSinkServices<TestDbSink>();

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(TestSink) &&
            descriptor.Lifetime == ServiceLifetime.Scoped);
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService) &&
            descriptor.ImplementationType == typeof(KafkaSinkService<TestSink, string, string>));
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(TestDbSink) &&
            descriptor.Lifetime == ServiceLifetime.Scoped);
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService) &&
            descriptor.ImplementationType == typeof(DbSinkService<TestDbSink>));
    }

    [Fact]
    public void Sink_job_execute_init_returns_completion_flag()
    {
        var method = typeof(SinkJob<>).GetMethod(nameof(SinkJob<IDbSinkClient>.ExecuteInitAsync));
        Assert.Equal(typeof(Task<bool>), method!.ReturnType);
    }

    private static KafkaOption TestOptions() => new()
    {
        BootstrapServers = "localhost:9092",
        Registry = "http://localhost:8081"
    };

    private sealed class TestSink(KafkaOption options, int batchSize = 300)
        : KafkaSink<string, string>(
            "test-sink",
            options,
            KafkaSinkDeserializerType.Native,
            KafkaSinkDeserializerType.Native,
            batchSize: batchSize)
    {
        protected override IEnumerable<string> TopicNames => ["roles"];

        protected override Task ConsumeAsync(
            IEnumerable<ConsumeResult<string, string>> consumeResults,
            CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed record TestPayload(string Name);

    private sealed class TestDbSink : IDbSinkClient
    {
        public Task<(string? LastId, bool Eof)> InitDataAsync(
            string jobName,
            string? lastId,
            CancellationToken cancellationToken) => Task.FromResult<(string?, bool)>((null, true));

        public IEnumerable<string> GetCdcTopics() => ["cdc.roles"];

        public Task DataChangedAsync(
            string jobName,
            IEnumerable<ConsumeResult<GenericRecord, GenericRecord>> cdcItems,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public void Dispose()
        {
        }
    }
}
