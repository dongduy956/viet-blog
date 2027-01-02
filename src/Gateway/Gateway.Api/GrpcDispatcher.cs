using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Contracts.Protos.Auth;
using Contracts.Protos.Common;
using Contracts.Protos.Jobs;
using Contracts.Results;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;

namespace Gateway.Api;

public class GrpcDispatcher
{
    public const string HttpClientName = "GrpcServices";
    private readonly Dictionary<string, ServiceInfo> _serviceMap = [];

    public GrpcDispatcher()
    {
        var assembly = typeof(ServiceResult).Assembly;

        Register("auth", "Contracts.Protos.Auth", assembly);
        Register("user", "Contracts.Protos.Auth", assembly);
        Register("permission", "Contracts.Protos.Auth", assembly);
        Register("role", "Contracts.Protos.Auth", assembly);
        Register("post", "Contracts.Protos.Post", assembly);
        Register("category", "Contracts.Protos.Post", assembly);
        Register("series", "Contracts.Protos.Post", assembly);
        Register("tag", "Contracts.Protos.Post", assembly);
        Register("shortlink", "Contracts.Protos.Post", assembly, "ShortLink");
        Register("media", "Contracts.Protos.Media", assembly);
        Register("notification", "Contracts.Protos.Notification", assembly);
        Register("job", "Contracts.Protos.Jobs", assembly);
        Register("reporting", "Contracts.Protos.Reporting", assembly);
        Register("assistant", "Contracts.Protos.Assistant", assembly);
    }

    public async Task<GrpcDispatchResult> DispatchAsync(
        GrpcChannel channel,
        string serviceName,
        string grpcMethod,
        Dictionary<string, object?> args,
        string? bearerToken = null,
        CancellationToken cancellationToken = default,
        TimeSpan? timeout = null,
        Metadata? clientHeaders = null)
    {
        var service = GetService(serviceName);
        var methodName = NormalizeMethodName(grpcMethod);
        var requestType = GetRequestType(service, methodName);
        var request = CreateRequest(requestType, args);
        var client = Activator.CreateInstance(service.ClientType, channel)!;
        var method = GetClientMethod(service.ClientType, methodName, requestType);

        using var call = (IDisposable)method.Invoke(client, [request, CreateCallOptions(bearerToken, cancellationToken, timeout, clientHeaders)])!;
        dynamic response = await ((dynamic)call).ResponseAsync;
        var message = (IMessage)response;

        return new GrpcDispatchResult(GrpcResponseJsonFormatter.Format(message), message.GetResponseResult());
    }

    public AsyncServerStreamingCall<ExportFileChunk> DispatchFile(
        GrpcChannel channel,
        string serviceName,
        string grpcMethod,
        Dictionary<string, object?> args,
        string? bearerToken = null,
        CancellationToken cancellationToken = default,
        TimeSpan? timeout = null,
        Metadata? clientHeaders = null)
    {
        var service = GetService(serviceName);
        var methodName = NormalizeMethodName(grpcMethod);
        var requestType = GetRequestType(service, methodName, serverStreaming: true);
        var method = GetClientMethod(service.ClientType, methodName, requestType, serverStreaming: true);
        if (method.ReturnType != typeof(AsyncServerStreamingCall<ExportFileChunk>))
            throw new InvalidOperationException($"gRPC method {methodName} does not return an export file stream.");
        var request = CreateValidatedRequest(requestType, args);
        var client = Activator.CreateInstance(service.ClientType, channel)!;
        return (AsyncServerStreamingCall<ExportFileChunk>)method.Invoke(client,
            [request, CreateCallOptions(bearerToken, cancellationToken, timeout, clientHeaders)])!;
    }

    /// <summary>Calls an RPC that streams messages of any type.</summary>
    public IAsyncEnumerable<IMessage> DispatchStream(
        GrpcChannel channel,
        string serviceName,
        string grpcMethod,
        Dictionary<string, object?> args,
        string? bearerToken = null,
        CancellationToken cancellationToken = default,
        TimeSpan? timeout = null,
        Metadata? clientHeaders = null)
    {
        var service = GetService(serviceName);
        var methodName = NormalizeMethodName(grpcMethod);
        var requestType = GetRequestType(service, methodName, serverStreaming: true);
        var method = GetClientMethod(service.ClientType, methodName, requestType, serverStreaming: true);
        var client = Activator.CreateInstance(service.ClientType, channel)!;
        var call = method.Invoke(client,
            [CreateRequest(requestType, args), CreateCallOptions(bearerToken, cancellationToken, timeout, clientHeaders)])!;
        return (IAsyncEnumerable<IMessage>)typeof(GrpcDispatcher)
            .GetMethod(nameof(ReadMessagesAsync), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(method.ReturnType.GetGenericArguments()[0])
            .Invoke(null, [call])!;
    }

    private static async IAsyncEnumerable<IMessage> ReadMessagesAsync<T>(AsyncServerStreamingCall<T> call) where T : IMessage
    {
        using (call)
            while (await call.ResponseStream.MoveNext(CancellationToken.None))
                yield return call.ResponseStream.Current;
    }

    private ServiceInfo GetService(string serviceName) =>
        _serviceMap.TryGetValue(serviceName.ToLowerInvariant(), out var service)
            ? service
            : throw new InvalidOperationException($"Unknown service: {serviceName}");

    private static Type GetRequestType(ServiceInfo service, string methodName, bool serverStreaming = false)
    {
        var clientMethodName = serverStreaming ? methodName : $"{methodName}Async";
        var method = service.ClientType
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(candidate =>
            {
                if (candidate.Name != clientMethodName) return false;
                var parameters = candidate.GetParameters();
                return parameters.Length == 2 && parameters[1].ParameterType == typeof(CallOptions);
            });

        return method?.GetParameters()[0].ParameterType
            ?? throw new InvalidOperationException($"Request type not found for gRPC method: {clientMethodName}");
    }

    private static MethodInfo GetClientMethod(Type clientType, string methodName, Type requestType, bool serverStreaming = false) =>
        clientType.GetMethod(serverStreaming ? methodName : $"{methodName}Async", [requestType, typeof(CallOptions)])
        ?? throw new InvalidOperationException($"gRPC method not found: {methodName}");

    private static object CreateRequest(Type requestType, IReadOnlyDictionary<string, object?> args) =>
        CreateRequestCore(requestType, args, validateArguments: false);

    private static object CreateValidatedRequest(Type requestType, IReadOnlyDictionary<string, object?> args) =>
        CreateRequestCore(requestType, args, validateArguments: true);

    private static object CreateRequestCore(Type requestType, IReadOnlyDictionary<string, object?> args, bool validateArguments)
    {
        var request = Activator.CreateInstance(requestType)
            ?? throw new InvalidOperationException($"Unable to create request: {requestType.Name}");

        foreach (var (name, rawValue) in args)
            SetRequestProperty(request, requestType, name, rawValue, validateArguments);

        return request;
    }

    private static void SetRequestProperty(object request, Type requestType, string name, object? rawValue, bool validateArguments)
    {
        if (rawValue == null || rawValue is JsonElement { ValueKind: JsonValueKind.Null }) return;

        var property = requestType.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
        if (property == null) return;

        object? value;
        try
        {
            value = ConvertValue(rawValue, property.PropertyType);
        }
        catch (Exception exception) when (validateArguments && exception is
            JsonException or FormatException or InvalidOperationException or OverflowException or ArgumentException)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid value for '{name}'."));
        }
        if (value == null)
        {
            if (validateArguments)
                throw new RpcException(new Status(StatusCode.InvalidArgument, $"Invalid value for '{name}'."));
            return;
        }

        if (property.CanWrite)
            property.SetValue(request, value);
        else
            CopyToReadOnlyRepeatedField(request, property, value);
    }

    private static CallOptions CreateCallOptions(
        string? bearerToken, CancellationToken cancellationToken, TimeSpan? timeout, Metadata? clientHeaders)
    {
        var headers = clientHeaders ?? [];
        if (!string.IsNullOrWhiteSpace(bearerToken))
            headers.Add("Authorization", $"Bearer {bearerToken}");

        return new CallOptions(headers,
            deadline: timeout.HasValue ? DateTime.UtcNow.Add(timeout.Value) : null,
            cancellationToken: cancellationToken);
    }

    private void Register(string serviceName, string @namespace, Assembly assembly, string? clientName = null)
    {
        var name = clientName ?? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(serviceName);
        var clientType = assembly.GetType($"{@namespace}.{name}GrpcService+{name}GrpcServiceClient")
            ?? throw new InvalidOperationException($"Client type not found for: {serviceName}");

        _serviceMap[serviceName] = new(clientType, @namespace, assembly);
    }

    private static string NormalizeMethodName(string grpcMethod) =>
        string.IsNullOrEmpty(grpcMethod) ? string.Empty : char.ToUpperInvariant(grpcMethod[0]) + grpcMethod[1..];

    private static object? ConvertValue(object value, Type targetType)
    {
        if (targetType.IsInstanceOfType(value)) return value;
        if (value is byte[] bytes && targetType == typeof(ByteString)) return ByteString.CopyFrom(bytes);

        return value switch
        {
            string text => ConvertString(text, targetType),
            JsonElement element => ConvertJsonElement(element, targetType),
            long number when targetType == typeof(int) => (int)number,
            int number when targetType == typeof(long) => (long)number,
            _ => TryChangeType(value, targetType)
        };
    }

    private static object? ConvertString(string value, Type targetType)
    {
        if (targetType == typeof(string)) return value;
        if (targetType == typeof(ByteString))
        {
            var separator = value.IndexOf(',', StringComparison.Ordinal);
            if (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && separator >= 0)
                value = value[(separator + 1)..];
            return ByteString.FromBase64(value);
        }

        var underlyingType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (underlyingType == typeof(bool))
        {
            if (bool.TryParse(value, out var b)) return b;
            return null;
        }
        if (underlyingType == typeof(int))
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) return i;
            return null;
        }
        if (underlyingType == typeof(long))
        {
            if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l)) return l;
            return null;
        }
        if (underlyingType == typeof(double))
        {
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
            return null;
        }
        if (targetType == typeof(Google.Protobuf.WellKnownTypes.Timestamp))
        {
            if (DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var dto))
                return Google.Protobuf.WellKnownTypes.Timestamp.FromDateTimeOffset(dto);
            return null;
        }

        if (IsRepeatedField(targetType))
        {
            var itemType = targetType.GetGenericArguments()[0];
            var result = Activator.CreateInstance(targetType);
            var add = targetType.GetMethod("Add", [itemType]);
            if (result == null || add == null) return null;

            var trimmed = value.Trim();
            if (trimmed.StartsWith('['))
            {
                try
                {
                    using var document = JsonDocument.Parse(trimmed);
                    return ConvertRepeatedField(document.RootElement, targetType);
                }
                catch (JsonException) { return null; }
            }

            var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var part in parts)
            {
                var itemVal = ConvertValue(part, itemType);
                if (itemVal == null) return null;
                add.Invoke(result, [itemVal]);
            }
            return result;
        }

        try
        {
            return JsonSerializer.Deserialize(value, targetType);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static object? ConvertJsonElement(JsonElement value, Type targetType)
    {
        if (value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind == JsonValueKind.String) return ConvertString(value.GetString() ?? string.Empty, targetType);
        if (targetType == typeof(string)) return value.GetString();
        if (targetType == typeof(long)) return value.GetInt64();
        if (targetType == typeof(int)) return value.GetInt32();
        if (targetType == typeof(bool)) return value.GetBoolean();
        if (targetType == typeof(double)) return value.GetDouble();
        if (targetType == typeof(Google.Protobuf.WellKnownTypes.Timestamp) && value.ValueKind == JsonValueKind.String)
            return ConvertString(value.GetString() ?? string.Empty, targetType);
        if (IsRepeatedField(targetType)) return ConvertRepeatedField(value, targetType);
        if (value.ValueKind == JsonValueKind.Object && typeof(IMessage).IsAssignableFrom(targetType))
            return ConvertJsonObject(value, targetType);

        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        return JsonSerializer.Deserialize(value.GetRawText(), type);
    }

    private static object? ConvertJsonObject(JsonElement value, Type targetType)
    {
        var result = Activator.CreateInstance(targetType);
        if (result == null) return null;

        foreach (var property in value.EnumerateObject())
            SetRequestProperty(result, targetType, property.Name, property.Value, validateArguments: false);

        return result;
    }

    private static object? ConvertRepeatedField(JsonElement value, Type targetType)
    {
        if (value.ValueKind != JsonValueKind.Array) return null;

        var itemType = targetType.GetGenericArguments()[0];
        var result = Activator.CreateInstance(targetType);
        var add = targetType.GetMethod("Add", [itemType]);
        if (result == null || add == null) return null;

        foreach (var item in value.EnumerateArray())
        {
            var converted = ConvertValue(item, itemType);
            if (converted == null) return null;
            add.Invoke(result, [converted]);
        }

        return result;
    }

    private static void CopyToReadOnlyRepeatedField(object request, PropertyInfo property, object value)
    {
        if (!IsRepeatedField(property.PropertyType) || value is not IEnumerable items) return;

        var target = property.GetValue(request);
        var itemType = property.PropertyType.GetGenericArguments()[0];
        var clear = property.PropertyType.GetMethod("Clear");
        var add = property.PropertyType.GetMethod("Add", [itemType]);
        if (target == null || clear == null || add == null) return;

        clear.Invoke(target, null);
        foreach (var item in items)
            add.Invoke(target, [item]);
    }

    private static bool IsRepeatedField(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition().Name == "RepeatedField`1";

    private static object? TryChangeType(object value, Type targetType)
    {
        try { return Convert.ChangeType(value, targetType); }
        catch (InvalidCastException) { return null; }
        catch (FormatException) { return null; }
        catch (OverflowException) { return null; }
    }

    private sealed record ServiceInfo(Type ClientType, string Namespace, Assembly Assembly);
}

public sealed record GrpcDispatchResult(string Json, ResponseResult? Result);
