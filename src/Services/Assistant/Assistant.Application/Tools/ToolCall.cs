using Contracts.Protos.Common;
using Contracts.Results;
using Google.Protobuf;
using Grpc.Core;
using ModelContextProtocol;

namespace Assistant.Application.Tools;

/// <summary>Calls an owning service and words its failures for the model, without leaking technical details.</summary>
internal static class ToolCall
{
    public static async Task<T> RunAsync<T>(AsyncUnaryCall<T> call) where T : class, IMessage
    {
        try
        {
            var response = await call;
            return response.GetResponseResult() is { Success: false } result
                ? throw Failure<T>(result.StatusCode, result.Errors.FirstOrDefault())
                : response;
        }
        catch (RpcException exception) when (exception.StatusCode != StatusCode.Cancelled)
        {
            throw Failure<T>(exception.StatusCode switch
            {
                StatusCode.PermissionDenied => 403,
                StatusCode.Unauthenticated => 401,
                _ => 500
            }, null);
        }
    }

    /// <summary>Same as <see cref="RunAsync{T}"/>, but null when the service does not know the item.</summary>
    public static async Task<T?> FindAsync<T>(AsyncUnaryCall<T> call) where T : class, IMessage
    {
        try
        {
            var response = await call;
            return response.GetResponseResult() switch
            {
                { Success: false, StatusCode: 404 } => null,
                { Success: false } result => throw Failure<T>(result.StatusCode, result.Errors.FirstOrDefault()),
                _ => response
            };
        }
        catch (RpcException exception) when (exception.StatusCode != StatusCode.Cancelled)
        {
            throw Failure<T>(500, null);
        }
    }

    // Contracts.Protos.Post -> "Post data is unavailable right now."
    private static ServiceFailureException Failure<T>(int statusCode, ResponseError? error) => new(statusCode, error?.Code, statusCode switch
    {
        400 or 404 or 409 when !string.IsNullOrEmpty(error?.Message) => error.Message,
        401 => "The person has to sign in again before this can be looked up.",
        403 => "The person asking does not have the permission needed for this data.",
        _ => $"{typeof(T).Namespace!.Split('.')[^1]} data is unavailable right now."
    });
}

/// <summary>Why the owning service refused or could not answer. The message is worded for the model.</summary>
internal sealed class ServiceFailureException(int statusCode, string? code, string message) : McpException(message)
{
    public int StatusCode => statusCode;

    public string? Code => code;
}
