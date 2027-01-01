namespace Gateway.Api.Configurations;

public class GatewaySecurityOptions
{
    public const string SectionName = "Gateway";

    public CorsOptions Cors { get; set; } = new();
    public RateLimitOptions RateLimit { get; set; } = new();

    /// <summary>
    /// CIDR ranges of the proxies in front of the Gateway. While empty, X-Forwarded-For is ignored and
    /// everyone behind the same proxy shares one rate limit.
    /// </summary>
    public string[] TrustedProxyNetworks { get; set; } = [];
}

public class CorsOptions
{
    public string[] AllowedOrigins { get; set; } = ["http://localhost:3000"];
    public string[] AllowedMethods { get; set; } = ["GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS"];
    public string[] AllowedHeaders { get; set; } = ["Content-Type", "Authorization", "X-Requested-With"];
    public bool AllowCredentials { get; set; }
}

public class RateLimitOptions
{
    public int PermitLimit { get; set; } = 100;
    public int WindowMinutes { get; set; } = 1;
    public int QueueLimit { get; set; } = 0;
    public int QueueProcessingOrder { get; set; } = 0; // 0=OldestFirst, 1=NewestFirst
}
