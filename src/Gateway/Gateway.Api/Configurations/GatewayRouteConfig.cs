namespace Gateway.Api.Configurations;

public class GatewayRouteConfig
{
    public string HttpMethod { get; set; } = string.Empty;
    public string HttpPath { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;
    public string? GrpcMethod { get; set; }
    public bool RequireAuth { get; set; }
    public string? RequiredModule { get; set; }
    public long? RequiredActionBit { get; set; }
    public bool StreamFile { get; set; }

    /// <summary>The RPC returns a stream of messages. Each one is sent as a line of JSON as soon as it arrives.</summary>
    public bool StreamJson { get; set; }

    public int? TimeoutSeconds { get; set; }

    /// <summary>Requests per window for this route. Falls back to Gateway:RateLimit:PermitLimit.</summary>
    public int? RateLimitPermits { get; set; }
}
