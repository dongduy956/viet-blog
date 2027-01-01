using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.AspNetCore.Http;

namespace Assistant.Application.Tools;

/// <summary>Calls the owning service as the person asking, so that service applies its own permission checks.</summary>
public sealed class ForwardAuthorizationInterceptor(IHttpContextAccessor accessor) : Interceptor
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        var headers = new Metadata();
        foreach (var entry in context.Options.Headers ?? []) headers.Add(entry);
        // A token this host did not accept belongs to a guest, and the owning service would refuse the whole call.
        var authorization = accessor.HttpContext is { User.Identity.IsAuthenticated: true } caller
            ? caller.Request.Headers.Authorization.ToString()
            : null;
        if (!string.IsNullOrEmpty(authorization)) headers.Add("Authorization", authorization);

        var options = context.Options.WithHeaders(headers);
        if (options.Deadline == null) options = options.WithDeadline(DateTime.UtcNow.Add(Timeout));
        return continuation(request, new ClientInterceptorContext<TRequest, TResponse>(context.Method, context.Host, options));
    }
}
