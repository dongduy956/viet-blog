extern alias GatewayApi;

using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tests;

public class GatewayRateLimitTests
{
    [Fact]
    public async Task Rate_limit_is_partitioned_by_http_method_and_route_template()
    {
        await using var factory = new WebApplicationFactory<GatewayApi::Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Gateway:RateLimit:PermitLimit", "2");
                builder.UseSetting("Gateway:RateLimit:WindowMinutes", "1");
                builder.UseSetting("Jwt:PublicKey", TestSecurityConfiguration.JwtPublicKey);
                builder.UseSetting("Logging:LogLevel:Default", "Critical");
            });
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/users/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/users/2")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/users", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/auth/users/3")).StatusCode);
    }
}
