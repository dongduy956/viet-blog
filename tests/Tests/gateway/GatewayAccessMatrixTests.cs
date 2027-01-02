extern alias GatewayApi;

using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Contracts.Common;
using Gateway.Api;
using Gateway.Api.Configurations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

/// <summary>
/// Sends requests for every configured route through the real Gateway as a guest and with different rights.
/// No service runs behind it, so a request that is let through answers 503.
/// </summary>
public sealed class GatewayAccessMatrixTests(GatewayAccessMatrixTests.GatewayWeb gateway)
    : IClassFixture<GatewayAccessMatrixTests.GatewayWeb>
{
    private static readonly string[] Modules =
        ["posts", "categories", "tags", "series", "media", "comments", "users", "roles", "notifications", "settings",
            "short_links"];

    // These methods read the rights themselves, because they stream, accept a service key or filter what they return.
    private static readonly string[] CheckedByTheService =
        ["reporting", "job", "media.uploadFile", "media.deleteFile", "assistant.runAction"];

    private static readonly List<GatewayRouteConfig> Routes = LoadRoutes();

    public static IEnumerable<object[]> ProtectedRoutes() => Routes.Where(route => route.RequireAuth).Select(Row);

    public static IEnumerable<object[]> PublicRoutes() => Routes.Where(route => !route.RequireAuth).Select(Row);

    [Theory]
    [MemberData(nameof(ProtectedRoutes))]
    public async Task Protected_route_lets_only_the_needed_right_through(string method, string path)
    {
        var route = Routes.Single(item => item.HttpMethod == method && item.HttpPath == path);
        var needsRight = route.RequiredModule != null;
        var refused = needsRight ? HttpStatusCode.Forbidden : HttpStatusCode.ServiceUnavailable;
        var everythingElse = string.Join(',', Modules.Select(module =>
            $"{module}:{(module == route.RequiredModule ? 31 & ~route.RequiredActionBit : 31)}"));

        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(route, null));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(route, "invalid"));
        Assert.Equal(refused, await SendAsync(route, TestAccessToken.Create()));
        Assert.Equal(refused, await SendAsync(route, TestAccessToken.Create(everythingElse)));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await SendAsync(route, TestAccessToken.Create(TestAccessToken.FullAccess)));
        if (needsRight)
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await SendAsync(
                route, TestAccessToken.Create($"{route.RequiredModule}:{route.RequiredActionBit}")));
    }

    [Theory]
    [MemberData(nameof(PublicRoutes))]
    public async Task Public_route_serves_guests(string method, string path)
    {
        var route = Routes.Single(item => item.HttpMethod == method && item.HttpPath == path);

        Assert.Null(route.RequiredModule);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await SendAsync(route, null));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await SendAsync(route, "invalid"));
    }

    // A service can be called without the Gateway, so both must ask for the same right.
    [Fact]
    public void Every_route_asks_for_the_same_right_as_its_service()
    {
        var requirements = (IEnumerable)typeof(ICurrentUser).Assembly.GetType("Contracts.Common.GrpcAuthorizationPolicy")!
            .GetField("Requirements", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var policy = requirements.Cast<object>().ToDictionary(
            entry => (string)Get(entry, "Key")!,
            entry => (Module: (string?)Get(Get(entry, "Value")!, "Module"), ActionBit: (long)Get(Get(entry, "Value")!, "ActionBit")!),
            StringComparer.OrdinalIgnoreCase);

        var differences = Routes
            .Where(route => !CheckedByTheService.Contains(route.ServiceName) &&
                !CheckedByTheService.Contains($"{route.ServiceName}.{route.GrpcMethod}"))
            .Select(route =>
            {
                (string? Module, long ActionBit)? service = policy.TryGetValue(RpcOf(route), out var found) ? found : null;
                (string? Module, long ActionBit)? configured = route.RequireAuth
                    ? (route.RequiredModule, route.RequiredActionBit ?? 0) : null;
                return service == configured ? null : $"{route.HttpMethod} {route.HttpPath}: gateway {configured}, service {service}";
            })
            .Where(difference => difference != null);

        Assert.Empty(differences);
    }

    private static object? Get(object target, string property) => target.GetType()
        .GetProperty(property, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target);

    private static string RpcOf(GatewayRouteConfig route)
    {
        var services = (IDictionary)typeof(GrpcDispatcher)
            .GetField("_serviceMap", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(new GrpcDispatcher())!;
        var client = (Type)Get(services[route.ServiceName]!, "ClientType")!;
        var service = client.DeclaringType!.GetField("__ServiceName", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);
        return $"/{service}/{route.GrpcMethod}";
    }

    private static object[] Row(GatewayRouteConfig route) => [route.HttpMethod, route.HttpPath];

    private async Task<HttpStatusCode> SendAsync(GatewayRouteConfig route, string? token)
    {
        var path = string.Join('/', route.HttpPath.Split('/').Select(part => part.StartsWith('{') ? "101" : part));
        using var request = new HttpRequestMessage(new HttpMethod(route.HttpMethod), path);
        if (route.HttpMethod != "GET") request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await gateway.Http.SendAsync(request);
        return response.StatusCode;
    }

    private static List<GatewayRouteConfig> LoadRoutes()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "App.slnx"))) directory = directory.Parent;
        var json = File.ReadAllText(Path.Combine(directory.FullName, "src", "Gateway", "Gateway.Api", "appsettings.json"));
        return JsonDocument.Parse(json).RootElement.GetProperty("Routes").Deserialize<List<GatewayRouteConfig>>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    public sealed class GatewayWeb : IDisposable
    {
        private readonly Factory factory = new();

        public GatewayWeb() => Http = factory.CreateClient();

        public HttpClient Http { get; }

        public void Dispose()
        {
            Http.Dispose();
            factory.Dispose();
        }

        private sealed class Factory : WebApplicationFactory<GatewayApi::Program>
        {
            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseSetting("Gateway:RateLimit:PermitLimit", int.MaxValue.ToString());
                builder.UseSetting("Jwt:PublicKey", TestSecurityConfiguration.JwtPublicKey);
                builder.UseSetting("Observability:Enabled", "false");
                builder.UseSetting("Logging:LogLevel:Default", "Critical");
                builder.ConfigureTestServices(services => services.AddHttpClient(GrpcDispatcher.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new NoService()));
            }
        }

        private sealed class NoService : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Version = HttpVersion.Version20,
                    RequestMessage = request
                });
        }
    }
}
