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
    public int? TimeoutSeconds { get; set; }
}
