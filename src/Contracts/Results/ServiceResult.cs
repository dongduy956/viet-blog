using System.Text.Json;
using System.Text.Json.Serialization;
using Contracts.Protos.Common;
using Google.Protobuf;

namespace Contracts.Results;

public sealed record ServiceError(int StatusCode, string Code, string Message, string? Target = null)
{
    public static ServiceError Validation(string message, string? target = null, string code = "validation_error") =>
        new(400, code, message, target);

    public static ServiceError Unauthorized(string message = "Authentication required", string code = "unauthorized") =>
        new(401, code, message);

    public static ServiceError Forbidden(string message = "Insufficient permissions", string code = "forbidden") =>
        new(403, code, message);

    public static ServiceError NotFound(string message, string code = "not_found") =>
        new(404, code, message);

    public static ServiceError Conflict(string message, string code = "conflict", string? target = null) =>
        new(409, code, message, target);

    public static ServiceError FailedPrecondition(string message, string code = "failed_precondition") =>
        new(400, code, message);

    public static ServiceError TooManyRequests(string message, string code = "too_many_requests") =>
        new(429, code, message);

    public static ServiceError Internal(string message, string code = "internal_error") =>
        new(500, code, message);
}

public sealed class ServiceResult
{
    private ServiceResult(IReadOnlyList<ServiceError> errors) => Errors = errors;

    [JsonIgnore]
    public IReadOnlyList<ServiceError> Errors { get; }

    [JsonIgnore]
    public bool IsSuccess => Errors.Count == 0;

    [JsonPropertyName("data")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Data => null;

    [JsonPropertyName("hasError")]
    public bool HasError => !IsSuccess;

    [JsonPropertyName("errors")]
    public List<string> ErrorMessages => Errors.Select(error => error.Message).ToList();

    public static ServiceResult Success() => new([]);
    public static ServiceResult<T> Success<T>(T value) => ServiceResult<T>.Success(value);
    public static ServiceResult Failure(ServiceError error) => new([error]);
    public static ServiceResult Failure(IEnumerable<ServiceError> errors) => new(errors.ToArray());

    public string ToJson() => ServiceResultJson.Serialize(this);
}

public sealed class ServiceResult<T>
{
    private ServiceResult(T? value, IReadOnlyList<ServiceError> errors)
    {
        Value = value;
        Errors = errors;
    }

    [JsonIgnore]
    public T? Value { get; }

    [JsonIgnore]
    public IReadOnlyList<ServiceError> Errors { get; }

    [JsonIgnore]
    public bool IsSuccess => Errors.Count == 0;

    [JsonPropertyName("data")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Data => IsSuccess ? Value : null;

    [JsonPropertyName("hasError")]
    public bool HasError => !IsSuccess;

    [JsonPropertyName("errors")]
    public List<string> ErrorMessages => Errors.Select(error => error.Message).ToList();

    public static ServiceResult<T> Success(T value) => new(value, []);
    public static ServiceResult<T> Failure(ServiceError error) => new(default, [error]);
    public static ServiceResult<T> Failure(IEnumerable<ServiceError> errors) => new(default, errors.ToArray());

    public string ToJson() => ServiceResultJson.Serialize(this);
}

internal static class ServiceResultJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize<T>(T result) => JsonSerializer.Serialize(result, Options);
}

public static class ServiceResultGrpcExtensions
{
    public static TResponse ToGrpcResponse<TValue, TResponse>(
        this ServiceResult<TValue> result,
        Func<TValue, TResponse> successFactory)
        where TResponse : class, IMessage, new()
    {
        if (result.IsSuccess)
            return successFactory(result.Value!);

        return CreateFailureResponse<TResponse>(result.Errors);
    }

    public static TResponse ToGrpcResponse<TResponse>(
        this ServiceResult result,
        Func<TResponse> successFactory)
        where TResponse : class, IMessage, new()
    {
        if (result.IsSuccess)
            return successFactory();

        return CreateFailureResponse<TResponse>(result.Errors);
    }

    public static ResponseResult? GetResponseResult(this IMessage response)
    {
        var resultField = response.Descriptor.FindFieldByName("result");
        return resultField?.Accessor.GetValue(response) as ResponseResult;
    }

    private static TResponse CreateFailureResponse<TResponse>(IReadOnlyList<ServiceError> errors)
        where TResponse : class, IMessage, new()
    {
        var response = new TResponse();
        var resultField = response.Descriptor.FindFieldByName("result")
            ?? throw new InvalidOperationException($"{typeof(TResponse).Name} must define a 'result' field.");
        resultField.Accessor.SetValue(response, ToResponseResult(errors));
        return response;
    }

    private static ResponseResult ToResponseResult(IReadOnlyList<ServiceError> errors)
    {
        var response = new ResponseResult
        {
            Success = false,
            StatusCode = errors.Count == 0 ? 500 : errors.Max(error => error.StatusCode)
        };
        response.Errors.AddRange(errors.Select(error => new ResponseError
        {
            Code = error.Code,
            Message = error.Message,
            Target = error.Target ?? string.Empty
        }));
        return response;
    }
}
