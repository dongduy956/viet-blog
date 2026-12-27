namespace Observability;

public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    public bool Enabled { get; set; } = true;
    public string ServiceNamespace { get; set; } = "app";
    public string OtlpEndpoint { get; set; } = "http://localhost:4317";
    public string? DeploymentEnvironment { get; set; }
    public double TracingSamplingRatio { get; set; } = 1d;
    public int MetricExportIntervalMilliseconds { get; set; } = 10_000;
}
