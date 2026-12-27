using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.EventLog;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Observability;

public static class ObservabilityExtensions
{
    private static readonly JsonSerializerOptions HealthJsonOptions = new(JsonSerializerDefaults.Web);

    public static WebApplicationBuilder AddAppObservability(
        this WebApplicationBuilder builder,
        string defaultServiceName,
        bool enableGrpcHealthChecks = false)
    {
        builder.Services
            .AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"]);

        if (enableGrpcHealthChecks)
        {
            builder.Services.AddGrpcHealthChecks();
        }

        var options = builder.Configuration
            .GetSection(ObservabilityOptions.SectionName)
            .Get<ObservabilityOptions>() ?? new ObservabilityOptions();

        if (!options.Enabled || builder.Configuration.GetValue<bool>("OTEL_SDK_DISABLED"))
        {
            return builder;
        }

        var serviceName = builder.Configuration["OTEL_SERVICE_NAME"] ?? defaultServiceName;
        var deploymentEnvironment = options.DeploymentEnvironment ?? builder.Environment.EnvironmentName;
        var endpoint = ResolveOtlpEndpoint(builder.Configuration, options);
        var samplingRatio = Math.Clamp(options.TracingSamplingRatio, 0d, 1d);
        var metricExportIntervalMilliseconds = ResolveMetricExportInterval(
            builder.Configuration,
            options);

        if (OperatingSystem.IsWindows())
        {
            builder.Logging.AddFilter<EventLogLoggerProvider>((_, _) => false);
        }

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
            logging.ParseStateValues = true;
            logging.SetResourceBuilder(CreateResourceBuilder(
                serviceName,
                options.ServiceNamespace,
                deploymentEnvironment));
            logging.AddOtlpExporter(exporter => ConfigureExporter(exporter, endpoint));
        });

        builder.Services
            .AddOpenTelemetry()
            .ConfigureResource(resource => ConfigureResource(
                resource,
                serviceName,
                options.ServiceNamespace,
                deploymentEnvironment))
            .WithTracing(tracing => tracing
                .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(samplingRatio)))
                .AddAspNetCoreInstrumentation(instrumentation =>
                {
                    instrumentation.RecordException = true;
                    instrumentation.Filter = context => !IsTelemetryNoise(context.Request.Path);
                })
                .AddHttpClientInstrumentation(instrumentation => instrumentation.RecordException = true)
                .AddSource("*", "Grpc.Net.Client", "Npgsql")
                .AddOtlpExporter(exporter => ConfigureExporter(exporter, endpoint)))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddMeter(
                    "Microsoft.AspNetCore.Diagnostics",
                    "Microsoft.AspNetCore.Hosting",
                    "Microsoft.AspNetCore.Http.Connections",
                    "Microsoft.AspNetCore.RateLimiting",
                    "Microsoft.AspNetCore.Routing",
                    "Microsoft.AspNetCore.Server.Kestrel",
                    "Npgsql",
                    "System.Net.Http",
                    "System.Net.NameResolution",
                    "System.Runtime")
                .AddOtlpExporter((exporter, readerOptions) =>
                {
                    ConfigureExporter(exporter, endpoint);
                    readerOptions.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds =
                        metricExportIntervalMilliseconds;
                }));

        return builder;
    }

    public static WebApplication MapAppObservability(
        this WebApplication app,
        bool enableGrpcHealthChecks = false)
    {
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("live"),
            ResponseWriter = WriteHealthResponseAsync
        });

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            ResponseWriter = WriteHealthResponseAsync
        });

        if (enableGrpcHealthChecks)
        {
            app.MapGrpcHealthChecksService();
        }

        return app;
    }

    private static ResourceBuilder CreateResourceBuilder(
        string serviceName,
        string serviceNamespace,
        string deploymentEnvironment)
    {
        var resource = ResourceBuilder.CreateDefault();
        ConfigureResource(resource, serviceName, serviceNamespace, deploymentEnvironment);
        return resource;
    }

    private static void ConfigureResource(
        ResourceBuilder resource,
        string serviceName,
        string serviceNamespace,
        string deploymentEnvironment)
    {
        var serviceVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "unknown";
        var serviceInstanceId = Environment.GetEnvironmentVariable("HOSTNAME") ?? Environment.MachineName;

        resource
            .AddService(
                serviceName,
                serviceNamespace,
                serviceVersion,
                serviceInstanceId: serviceInstanceId)
            .AddAttributes([
                new KeyValuePair<string, object>("deployment.environment.name", deploymentEnvironment),
                new KeyValuePair<string, object>("host.name", Environment.MachineName)
            ]);
    }

    private static Uri ResolveOtlpEndpoint(
        IConfiguration configuration,
        ObservabilityOptions options)
    {
        var value = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] ?? options.OtlpEndpoint;
        if (Uri.TryCreate(value, UriKind.Absolute, out var endpoint))
        {
            return endpoint;
        }

        throw new InvalidOperationException($"Invalid OTLP endpoint '{value}'.");
    }

    private static void ConfigureExporter(OtlpExporterOptions exporter, Uri endpoint)
    {
        exporter.Endpoint = endpoint;
        exporter.Protocol = OtlpExportProtocol.Grpc;
    }

    private static int ResolveMetricExportInterval(
        IConfiguration configuration,
        ObservabilityOptions options)
    {
        if (int.TryParse(configuration["OTEL_METRIC_EXPORT_INTERVAL"], out var configuredInterval) &&
            configuredInterval > 0)
        {
            return configuredInterval;
        }

        return Math.Clamp(options.MetricExportIntervalMilliseconds, 1_000, 300_000);
    }

    private static bool IsTelemetryNoise(PathString path) =>
        path.StartsWithSegments("/health") ||
        path.StartsWithSegments("/status") ||
        path.StartsWithSegments("/grpc.health.v1.Health");

    private static Task WriteHealthResponseAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var payload = new
        {
            status = report.Status.ToString().ToLowerInvariant(),
            durationMs = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.ToDictionary(
                entry => entry.Key,
                entry => new
                {
                    status = entry.Value.Status.ToString().ToLowerInvariant(),
                    durationMs = entry.Value.Duration.TotalMilliseconds,
                    entry.Value.Description
                })
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, HealthJsonOptions));
    }
}
