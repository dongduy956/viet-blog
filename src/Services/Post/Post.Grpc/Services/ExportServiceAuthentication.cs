using System.Security.Cryptography;
using System.Text;
using Contracts.Configurations;
using Contracts.Results;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Post.Grpc.Services;

internal static class ExportServiceAuthentication
{
    public static async Task<bool> TryAuthenticateAsync<TResponse>(
        ServerCallContext context,
        IOptions<ExportSourceOptions> options,
        IServerStreamWriter<TResponse> responseStream)
        where TResponse : class, IMessage, new()
    {
        if (IsAuthenticated(context, options)) return true;

        var failure = ServiceResult.Failure(
            ServiceError.Unauthorized("Export service authentication required", "export_auth_required"));
        await responseStream.WriteAsync(
            failure.ToGrpcResponse(() => new TResponse()),
            context.CancellationToken);
        return false;
    }

    private static bool IsAuthenticated(ServerCallContext context, IOptions<ExportSourceOptions> options)
    {
        var expectedKey = options.Value.ServiceKey;
        var suppliedKey = context.RequestHeaders.GetValue(ExportSourceOptions.KeyHeader) ?? string.Empty;
        var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
        var suppliedBytes = Encoding.UTF8.GetBytes(suppliedKey);
        return expectedKey.Length >= 32 &&
               suppliedBytes.Length == expectedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
    }
}
