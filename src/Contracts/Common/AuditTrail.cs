using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Contracts.Results;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Contracts.Common;

/// <summary>Who changed what in the admin pages. Auth keeps the entries of every service.</summary>
public interface IAuditTrail
{
    /// <summary>Returns at once. The entry is written in the background, so a slow audit log delays nobody.</summary>
    void Record(AuditEntry entry);
}

/// <summary>Where the entries go: Auth writes them to its database, the other services send them to Auth.</summary>
public interface IAuditSink
{
    Task WriteAsync(AuditEntryBatch batch, CancellationToken cancellationToken = default);
}

public static class AuditTrailExtensions
{
    public static IServiceCollection AddAuditTrail<TSink>(this IServiceCollection services) where TSink : class, IAuditSink
    {
        services.AddSingleton<IAuditSink, TSink>();
        services.AddSingleton<AuditTrailWorker>();
        services.AddSingleton<IAuditTrail>(provider => provider.GetRequiredService<AuditTrailWorker>());
        services.AddHostedService(provider => provider.GetRequiredService<AuditTrailWorker>());
        return services;
    }

    /// <summary>Needs Grpc:Auth and Exports:ServiceKey. Without them nothing is recorded.</summary>
    public static IServiceCollection AddRemoteAuditTrail(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<GrpcOptions>(configuration.GetSection(GrpcOptions.SectionName));
        services.Configure<ExportSourceOptions>(configuration.GetSection(ExportSourceOptions.SectionName));
        return services.AddAuditTrail<RemoteAuditSink>();
    }
}

/// <summary>Must come after <see cref="JwtValidationInterceptor"/>, which finds out who is calling.</summary>
public sealed class AuditInterceptor(IAuditTrail trail) : Interceptor
{
    public const string ClientAddressHeader = "x-client-address";
    public const string ClientAgentHeader = "x-client-agent";
    private const int LongestText = 300;
    private const int LongestDetails = 8_000;
    private static readonly string[] Secrets = ["password", "token", "code", "secret", "ticket"];

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        var response = await continuation(request, context);
        if (GrpcAuthorizationPolicy.AuditedModule(context.Method) is { } module &&
            request is IMessage message && response is IMessage answer &&
            answer.GetResponseResult() is not { Success: false })
            trail.Record(CreateEntry(module, message, answer, context));
        return response;
    }

    public override async Task ServerStreamingServerHandler<TRequest, TResponse>(
        TRequest request,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        ServerStreamingServerMethod<TRequest, TResponse> continuation)
    {
        var module = request is IMessage ? GrpcAuthorizationPolicy.AuditedModule(context.Method) : null;
        if (module == null)
        {
            await continuation(request, responseStream, context);
            return;
        }
        var watched = new WatchedStream<TResponse>(responseStream);
        await continuation(request, watched, context);
        if (!watched.Failed) trail.Record(CreateEntry(module, (IMessage)request, null, context));
    }

    private sealed class WatchedStream<T>(IServerStreamWriter<T> inner) : IServerStreamWriter<T>
    {
        public bool Failed { get; private set; }
        public WriteOptions? WriteOptions { get => inner.WriteOptions; set => inner.WriteOptions = value; }

        public Task WriteAsync(T message) => WriteAsync(message, CancellationToken.None);

        // The interface refuses a cancellation token unless the writer handles one.
        public Task WriteAsync(T message, CancellationToken cancellationToken)
        {
            Failed |= message is IMessage answer && answer.GetResponseResult() is { Success: false };
            return inner.WriteAsync(message, cancellationToken);
        }
    }

    private static AuditEntry CreateEntry(string module, IMessage request, IMessage? response, ServerCallContext context)
    {
        var user = new CurrentUser(new HttpContextAccessor { HttpContext = context.GetHttpContext() });
        return new AuditEntry
        {
            EventId = Guid.NewGuid().ToString("N"),
            ActorId = user.UserId,
            Action = context.Method[(context.Method.LastIndexOf('/') + 1)..],
            Module = module,
            EntityId = FindId(request) ?? (response == null ? null : FindId(response)) ?? 0,
            Details = Describe(request),
            IpAddress = context.RequestHeaders.GetValue(ClientAddressHeader) ?? string.Empty,
            UserAgent = context.RequestHeaders.GetValue(ClientAgentHeader) ?? string.Empty,
            CreatedAt = Timestamp.FromDateTime(DateTime.UtcNow)
        };
    }

    /// <summary>The ID of the message itself, or of the one object it carries.</summary>
    private static long? FindId(IMessage message)
    {
        foreach (var name in (string[])["id", "user_id", "role_id"])
            if (message.Descriptor.FindFieldByName(name) is { FieldType: FieldType.Int64, IsRepeated: false } field &&
                field.Accessor.GetValue(message) is long and > 0 and var id)
                return id;
        return message.Descriptor.Fields.InDeclarationOrder()
            .Where(field => field.FieldType == FieldType.Message && !field.IsRepeated && !field.IsMap)
            .Select(field => field.Accessor.GetValue(message) is IMessage inner &&
                inner.Descriptor.FindFieldByName("id") is { FieldType: FieldType.Int64 } id
                    ? (long?)id.Accessor.GetValue(inner) : null)
            .FirstOrDefault(id => id > 0);
    }

    internal static string Describe(IMessage request)
    {
        var copy = request.Descriptor.Parser.ParseFrom(WithoutFiles(request));
        var json = JsonNode.Parse(JsonFormatter.Default.Format(copy));
        Shorten(json);
        var details = json?.ToJsonString() ?? "{}";
        return details.Length <= LongestDetails ? details : """{"truncated":true}""";
    }

    private static ByteString WithoutFiles(IMessage request)
    {
        var copy = request.Descriptor.Parser.ParseFrom(request.ToByteString());
        foreach (var field in copy.Descriptor.Fields.InDeclarationOrder().Where(field => field.FieldType == FieldType.Bytes))
            field.Accessor.Clear(copy);
        return copy.ToByteString();
    }

    private static void Shorten(JsonNode? node)
    {
        if (node is JsonArray array)
        {
            for (var index = 0; index < array.Count; index++)
                if (ShortText(array[index]) is { } text) array[index] = text;
                else Shorten(array[index]);
        }
        else if (node is JsonObject item)
        {
            foreach (var (name, value) in item.ToArray())
                if (Secrets.Any(secret => name.EndsWith(secret, StringComparison.OrdinalIgnoreCase))) item[name] = "***";
                else if (ShortText(value) is { } text) item[name] = text;
                else Shorten(value);
        }
    }

    private static string? ShortText(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.String && value.GetValue<string>() is { Length: > LongestText } text
            ? text[..LongestText] + "…"
            : null;
}

public sealed class AuditTrailWorker(IAuditSink sink, ILogger<AuditTrailWorker> logger) : BackgroundService, IAuditTrail
{
    private const int BatchSize = 100;
    private const int Attempts = 8;
    private readonly Channel<AuditEntry> waiting = Channel.CreateBounded<AuditEntry>(10_000);

    public void Record(AuditEntry entry)
    {
        if (!waiting.Writer.TryWrite(entry)) LogLost(entry);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Lets the loop write what is left and end by itself.
        waiting.Writer.TryComplete();
        if (ExecuteTask != null) await Task.WhenAny(ExecuteTask, Task.Delay(TimeSpan.FromSeconds(5), cancellationToken));
        await base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (await waiting.Reader.WaitToReadAsync(stoppingToken))
        {
            var batch = new AuditEntryBatch();
            while (batch.Entries.Count < BatchSize && waiting.Reader.TryRead(out var entry)) batch.Entries.Add(entry);
            await WriteAsync(batch, stoppingToken);
        }
    }

    private async Task WriteAsync(AuditEntryBatch batch, CancellationToken stoppingToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await sink.WriteAsync(batch, stoppingToken);
                return;
            }
            catch (Exception exception) when (attempt < Attempts && !stoppingToken.IsCancellationRequested)
            {
                logger.LogDebug(exception, "Audit entries wait for another attempt");
                try { await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)), stoppingToken); }
                catch (OperationCanceledException) { /* One last attempt, which fails into the log. */ }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Audit entries could not be stored");
                foreach (var entry in batch.Entries) LogLost(entry);
                return;
            }
        }
    }

    private void LogLost(AuditEntry entry) => logger.LogWarning(
        "Audit entry was not stored: {Action} on {Module} {EntityId} by {ActorId} at {CreatedAt}",
        entry.Action, entry.Module, entry.EntityId, entry.ActorId, entry.CreatedAt);
}

public sealed class RemoteAuditSink(
    IOptions<GrpcOptions> addresses,
    IOptions<ExportSourceOptions> exports) : IAuditSink, IDisposable
{
    private readonly GrpcChannel? channel = string.IsNullOrWhiteSpace(addresses.Value.Auth) || exports.Value.ServiceKey.Length < 32
        ? null
        : GrpcChannel.ForAddress(addresses.Value.Auth);

    public async Task WriteAsync(AuditEntryBatch batch, CancellationToken cancellationToken = default)
    {
        if (channel == null) return;
        await new AuditGrpcService.AuditGrpcServiceClient(channel).RecordAuditEntriesAsync(
            batch,
            new Metadata { { ExportSourceOptions.KeyHeader, exports.Value.ServiceKey } },
            DateTime.UtcNow.AddSeconds(10),
            cancellationToken);
    }

    public void Dispose() => channel?.Dispose();
}
