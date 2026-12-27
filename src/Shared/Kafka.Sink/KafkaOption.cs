using System.IO.Compression;
using Confluent.Kafka;
using Confluent.SchemaRegistry;

namespace Kafka.Sink;

public class KafkaOption
{
    private CachedSchemaRegistryClient? cachedSchemaRegistryClient;

    public string SinkStateTopic { get; set; } = "sink_state";
    public string BootstrapServers { get; set; } = null!;
    public string? Registry { get; set; }
    public KafkaOptionSsl? Ssl { get; set; }
    public KafkaOptionSasl? Sasl { get; set; }

    public ProducerConfig CreateProducerConfig()
    {
        var config = new ProducerConfig
        {
            CompressionType = CompressionType.Snappy,
            CompressionLevel = (int)CompressionLevel.Optimal,
            BootstrapServers = BootstrapServers,
            AllowAutoCreateTopics = true,
            MessageMaxBytes = 100000000
        };
        ApplySecurity(config);
        return config;
    }

    public CachedSchemaRegistryClient? CachedSchemaRegistryClient
    {
        get
        {
            if (Registry is null)
                return null;

            return cachedSchemaRegistryClient ??= new CachedSchemaRegistryClient(
                new SchemaRegistryConfig { Url = Registry });
        }
    }

    public ConsumerConfig CreateConsumerConfig()
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = BootstrapServers,
            AllowAutoCreateTopics = true,
            EnableAutoCommit = false
        };
        ApplySecurity(config);
        return config;
    }

    public AdminClientConfig CreateAdminClientConfig()
    {
        var config = new AdminClientConfig { BootstrapServers = BootstrapServers };
        ApplySecurity(config);
        return config;
    }

    private void ApplySecurity(ClientConfig config)
    {
        if (Sasl is not null && !string.IsNullOrWhiteSpace(Sasl.User))
        {
            config.SecurityProtocol = SecurityProtocol.SaslPlaintext;
            config.SaslMechanism = Sasl.Mechanism;
            config.SaslUsername = Sasl.User;
            config.SaslPassword = Sasl.Password;
        }
        else if (Ssl is not null && !string.IsNullOrWhiteSpace(Ssl.SslCaLocation))
        {
            config.SslCaLocation = Ssl.SslCaLocation;
            config.SslKeystoreLocation = Ssl.SslKeystoreLocation;
            config.SslKeystorePassword = Ssl.SslKeystorePassword;
            config.SecurityProtocol = SecurityProtocol.Ssl;
        }
    }
}

public class KafkaOptionSsl
{
    public string? SslCaLocation { get; set; }
    public string? SslKeystoreLocation { get; set; }
    public string? SslKeystorePassword { get; set; }
}

public class KafkaOptionSasl
{
    public string? User { get; set; }
    public string? Password { get; set; }
    public SaslMechanism Mechanism { get; set; } = SaslMechanism.ScramSha512;
}
