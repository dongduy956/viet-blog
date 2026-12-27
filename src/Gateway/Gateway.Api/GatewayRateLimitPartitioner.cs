using Gateway.Api.Configurations;

namespace Gateway.Api;

internal static class GatewayRateLimitPartitioner
{
    private const string UnknownClient = "unknown";
    private const string UnmatchedRoute = "unmatched";

    internal static string CreatePartitionKey(HttpContext context, List<GatewayRouteConfig> routes)
    {
        var method = context.Request.Method.ToUpperInvariant();
        var path = context.Request.Path.Value ?? "/";
        var route = GatewayHandler.MatchRoute(routes, method, path);
        var routePattern = route?.HttpPath.ToLowerInvariant() ?? UnmatchedRoute;
        var client = context.Connection.RemoteIpAddress?.ToString() ?? UnknownClient;

        return $"{client}|{method}|{routePattern}";
    }
}
