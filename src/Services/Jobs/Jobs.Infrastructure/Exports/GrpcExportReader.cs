using System.Collections;
using System.Globalization;
using System.Reflection;
using Contracts.Configurations;
using Contracts.Protos.Common;
using Jobs.Application.Configurations;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Domain.Entities;
using Jobs.Domain.Interfaces;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Jobs.Infrastructure.Exports;

public sealed class GrpcExportReader(
    IExportDefinitionRegistry definitions,
    ExportGrpcChannels channels,
    IOptions<JobsOptions> jobsOptions,
    IOptions<ExportSourceOptions> sourceOptions) : IExportReader
{
    private static readonly MethodInfo ReadTypedMethod = typeof(GrpcExportReader)
        .GetMethod(nameof(ReadTyped), BindingFlags.Instance | BindingFlags.NonPublic)!;

    public ExportReadResult Read(JobEntity job, CancellationToken cancellationToken)
    {
        var request = ExportJobSerializer.Parse(job);
        var definition = definitions.Get(request.Definition);
        if (definition.ResourceType != request.ResourceType ||
            definition.ServiceName != request.ServiceName ||
            definition.MethodName != request.MethodName)
        {
            throw new InvalidOperationException("Export request metadata does not match its definition.");
        }

        var expectedSourceUrl = request.Source switch
        {
            ExportSources.Auth => jobsOptions.Value.AuthSourceUrl,
            ExportSources.Jobs => jobsOptions.Value.JobsSourceUrl,
            ExportSources.Post => jobsOptions.Value.PostSourceUrl,
            ExportSources.Notification => jobsOptions.Value.NotificationSourceUrl,
            _ => throw new InvalidOperationException($"Export source '{request.Source}' is not configured.")
        };
        if (!string.Equals(request.SourceUrl.TrimEnd('/'), expectedSourceUrl.TrimEnd('/'),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Export source address is not allowed.");
        }

        if (request.Headers is null || request.Headers.Count != definition.Columns.Count)
            throw new InvalidOperationException("Export headers do not match its definition.");

        var method = ReadTypedMethod.MakeGenericMethod(definition.RequestType, definition.ResponseType);
        var rows = (IAsyncEnumerable<IReadOnlyList<string?>>)method.Invoke(
            this, [request, definition, cancellationToken])!;
        return new ExportReadResult(request.Headers, rows);
    }

    private async IAsyncEnumerable<IReadOnlyList<string?>> ReadTyped<TRequest, TResponse>(
        CreateExportJob request,
        ExportDefinition definition,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        where TRequest : class, IMessage<TRequest>, new()
        where TResponse : class, IMessage<TResponse>, new()
    {
        var grpcRequest = JsonParser.Default.Parse<TRequest>(request.RequestJson);
        var grpcMethod = new Method<TRequest, TResponse>(
            MethodType.ServerStreaming,
            request.ServiceName,
            request.MethodName,
            CreateMarshaller<TRequest>(),
            CreateMarshaller<TResponse>());
        var headers = new Metadata { { ExportSourceOptions.KeyHeader, sourceOptions.Value.ServiceKey } };
        using var call = channels.GetInvoker(request.Source).AsyncServerStreamingCall(
            grpcMethod,
            null,
            new CallOptions(headers, cancellationToken: cancellationToken),
            grpcRequest);
        await foreach (var response in call.ResponseStream.ReadAllAsync(cancellationToken))
        {
            ThrowIfSourceFailed(response);
            yield return ExportRowMapper.Map(response, definition.Columns);
        }
    }

    private static void ThrowIfSourceFailed<TResponse>(TResponse response)
        where TResponse : class
    {
        var result = response.GetType()
            .GetProperty("Result", BindingFlags.Instance | BindingFlags.Public)?
            .GetValue(response) as ResponseResult;
        if (result is null || result.Success)
            return;

        var message = result.Errors.FirstOrDefault()?.Message;
        throw new InvalidOperationException(
            string.IsNullOrWhiteSpace(message)
                ? $"Export source failed with status {result.StatusCode}."
                : message);
    }

    private static Marshaller<T> CreateMarshaller<T>() where T : class, IMessage<T>, new() =>
        Marshallers.Create<T>(
            message => message.ToByteArray(),
            data =>
            {
                var message = new T();
                message.MergeFrom(data);
                return message;
            });
}

internal static class ExportRowMapper
{
    public static IReadOnlyList<string?> Map(
        object response,
        IReadOnlyList<ExportColumnDefinition> columns) =>
        columns.Select(column => MapValue(response, column)).ToArray();

    private static string? MapValue(object response, ExportColumnDefinition column)
    {
        var values = Resolve(response, column.Path.Split('.', StringSplitOptions.RemoveEmptyEntries)).ToArray();
        if (values.Length == 0) return null;
        if (column.NullIfDefault && values.Length == 1 && IsDefault(values[0])) return null;
        if (values.Length == 1) return Format(values[0]);
        return string.Join(column.Separator, values.Where(value => value != null).Select(Format));
    }

    private static IEnumerable<object?> Resolve(object? value, IReadOnlyList<string> path, int index = 0)
    {
        if (value == null) yield break;
        if (value is IEnumerable sequence && value is not string && value is not ByteString)
        {
            foreach (var item in sequence)
                foreach (var result in Resolve(item, path, index))
                    yield return result;
            yield break;
        }
        if (index == path.Count)
        {
            yield return value;
            yield break;
        }

        var property = value.GetType().GetProperty(path[index], BindingFlags.Instance | BindingFlags.Public)
            ?? throw new InvalidOperationException(
                $"Export property path '{string.Join('.', path)}' is invalid for '{value.GetType().Name}'.");
        foreach (var result in Resolve(property.GetValue(value), path, index + 1))
            yield return result;
    }

    private static string? Format(object? value)
    {
        if (value == null) return null;
        return value switch
        {
            bool boolean => boolean ? "true" : "false",
            Timestamp timestamp => timestamp.ToDateTime().ToString("O", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
    }

    private static bool IsDefault(object? value) => value switch
    {
        null => true,
        string text => string.IsNullOrEmpty(text),
        bool boolean => !boolean,
        IConvertible convertible when value.GetType().IsValueType =>
            convertible.ToDouble(CultureInfo.InvariantCulture) == 0,
        _ => false
    };
}
