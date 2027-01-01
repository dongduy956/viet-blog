extern alias GatewayApi;

using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Contracts.Protos.Assistant;
using Contracts.Results;
using Gateway.Api;
using Gateway.Api.Configurations;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tests;

public class GatewayAssistantTests
{
    private const string AskPath = "/api/assistant/ask";

    [Fact]
    public async Task Ask_binds_history_objects()
    {
        var handler = typeof(GrpcDispatcher).Assembly.GetType("Gateway.Api.GatewayHandler")!;
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = AskPath;
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(
            """{"message":"Còn tuần này?","locale":"en","history":[{"role":"user","text":"Bài hot?"},{"role":"assistant","text":"Top"}]}"""));
        var route = new GatewayRouteConfig { HttpMethod = "POST", HttpPath = AskPath, ServiceName = "assistant" };

        var args = await (Task<Dictionary<string, object?>>)handler
            .GetMethod("BuildArgsAsync", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [context, route])!;
        var question = Assert.IsType<AssistantQuestion>(typeof(GrpcDispatcher)
            .GetMethod("CreateRequest", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, [typeof(AssistantQuestion), args]));

        Assert.Equal(("Còn tuần này?", "en"), (question.Message, question.Locale));
        Assert.Equal([("user", "Bài hot?"), ("assistant", "Top")], question.History.Select(turn => (turn.Role, turn.Text)));
    }

    [Fact]
    public async Task Invalid_token_continues_as_guest()
    {
        await using var factory = new AssistantGatewayWeb();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "invalid");

        // Nothing listens on the assistant address, so reaching it answers 503 instead of 401.
        var response = await client.PostAsJsonAsync(AskPath, new { message = "Xin chào" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Route_limit_overrides_the_default()
    {
        await using var assistant = await StartAssistantAsync((_, stream) => stream.WriteAsync(QuotaExceeded()));
        await using var factory = new AssistantGatewayWeb(assistantAddress: assistant.Urls.Single());
        using var client = factory.CreateClient();

        var asks = await Task.WhenAll(Enumerable.Range(0, 11).Select(_ => client.PostAsJsonAsync(AskPath, new { message = "a" })));
        var others = new List<HttpStatusCode>();
        for (var index = 0; index < 3; index++) others.Add((await client.GetAsync("/api/roles")).StatusCode);

        Assert.Equal(1, asks.Count(response => response.StatusCode == HttpStatusCode.TooManyRequests));
        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], others);
    }

    // Compose passes an empty value when the operator has not set a network.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Forwarded_ip_is_ignored_by_default(string? trustedNetwork)
    {
        await using var factory = new AssistantGatewayWeb(remoteIp: "10.0.0.5", trustedNetwork);

        Assert.Equal([401, 401, 429], await CallRolesAsync(factory, "198.51.100.1", "198.51.100.2", "198.51.100.3"));
    }

    [Fact]
    public async Task Forwarded_ip_separates_users_behind_a_trusted_proxy()
    {
        await using var factory = new AssistantGatewayWeb(remoteIp: "10.0.0.5", trustedNetwork: "10.0.0.0/8");

        Assert.Equal([401, 401, 429, 401], await CallRolesAsync(factory,
            "198.51.100.1", "198.51.100.1", "198.51.100.1", "198.51.100.2"));
    }

    [Fact]
    public async Task Forwarded_ip_from_an_untrusted_source_is_ignored()
    {
        await using var factory = new AssistantGatewayWeb(remoteIp: "203.0.113.9", trustedNetwork: "10.0.0.0/8");

        Assert.Equal([401, 401, 429], await CallRolesAsync(factory, "198.51.100.1", "198.51.100.2", "198.51.100.3"));
    }

    [Fact]
    public async Task Only_the_address_added_by_the_proxy_counts()
    {
        await using var factory = new AssistantGatewayWeb(remoteIp: "10.0.0.5", trustedNetwork: "10.0.0.0/8");

        Assert.Equal([401, 401, 429], await CallRolesAsync(factory,
            "1.1.1.1, 198.51.100.7", "2.2.2.2, 198.51.100.7", "3.3.3.3, 198.51.100.7"));
    }

    [Fact]
    public async Task Answer_parts_reach_the_browser_as_they_are_written()
    {
        var mayContinue = new TaskCompletionSource();
        await using var assistant = await StartAssistantAsync(async (_, stream) =>
        {
            await stream.WriteAsync(new AssistantAnswerPart { Text = "Bài " });
            await mayContinue.Task;
            await stream.WriteAsync(new AssistantAnswerPart { Text = "Top\n", Restart = true });
            await stream.WriteAsync(new AssistantAnswerPart
            {
                Done = true,
                References = { new AssistantReference { Title = "Top", Url = "/posts/top", Detail = "3 lượt xem" } }
            });
        });
        await using var factory = new AssistantGatewayWeb(assistantAddress: assistant.Urls.Single());
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, AskPath) { Content = JsonContent.Create(new { message = "Bài hot?" }) },
            HttpCompletionOption.ResponseHeadersRead);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/x-ndjson", response.Content.Headers.ContentType!.MediaType);
        Assert.True(response.Headers.CacheControl!.NoTransform && response.Headers.CacheControl.NoStore);
        Assert.Equal("no", response.Headers.GetValues("X-Accel-Buffering").Single());
        Assert.Equal("Bài ", JsonDocument.Parse((await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)))!)
            .RootElement.GetProperty("text").GetString());
        mayContinue.SetResult();
        var second = JsonDocument.Parse((await reader.ReadLineAsync())!).RootElement;
        Assert.Equal(("Top\n", true), (second.GetProperty("text").GetString(), second.GetProperty("restart").GetBoolean()));
        var last = JsonDocument.Parse((await reader.ReadLineAsync())!).RootElement;
        Assert.True(last.GetProperty("done").GetBoolean());
        Assert.Equal("/posts/top", last.GetProperty("references")[0].GetProperty("url").GetString());
        Assert.Null(await reader.ReadLineAsync());
    }

    [Fact]
    public async Task Failure_before_any_text_keeps_its_status_code()
    {
        await using var assistant = await StartAssistantAsync((_, stream) => stream.WriteAsync(QuotaExceeded()));
        await using var factory = new AssistantGatewayWeb(assistantAddress: assistant.Urls.Single());

        var response = await factory.CreateClient().PostAsJsonAsync(AskPath, new { message = "Bài hot?" });

        Assert.Equal(HttpStatusCode.PaymentRequired, response.StatusCode);
        Assert.True(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("hasError").GetBoolean());
    }

    [Fact]
    public async Task Failure_after_some_text_is_the_last_line()
    {
        await using var assistant = await StartAssistantAsync(async (_, stream) =>
        {
            await stream.WriteAsync(new AssistantAnswerPart { Text = "Bài " });
            await stream.WriteAsync(QuotaExceeded());
        });
        await using var factory = new AssistantGatewayWeb(assistantAddress: assistant.Urls.Single());

        var response = await factory.CreateClient().PostAsJsonAsync(AskPath, new { message = "Bài hot?" });
        var lines = (await response.Content.ReadAsStringAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, lines.Length);
        var failure = JsonDocument.Parse(lines[1]).RootElement;
        Assert.Equal((true, 402), (failure.GetProperty("hasError").GetBoolean(), failure.GetProperty("statusCode").GetInt32()));
    }

    [Fact]
    public async Task Confirmed_action_needs_sign_in_and_reaches_the_assistant_unchanged()
    {
        await using var assistant = await StartAssistantAsync((_, _) => Task.CompletedTask);
        await using var factory = new AssistantGatewayWeb(assistantAddress: assistant.Urls.Single());
        using var client = factory.CreateClient();
        var action = new { operation = "DeletePosts", arguments = """{"ids":[9007199254740993]}""", locale = "vi" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/assistant/actions", action)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", host_assistant.CreateToken());
        var response = await client.PostAsJsonAsync("/api/assistant/actions", action);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""DeletePosts {"ids":[9007199254740993]} vi Bearer """,
            JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("message").GetString());
    }

    private static AssistantAnswerPart QuotaExceeded() => ServiceResult<AssistantAnswerPart>
        .Failure(new ServiceError(402, "assistant_quota_exceeded", "The assistant has used up its quota."))
        .ToGrpcResponse(part => part);

    private static async Task<WebApplication> StartAssistantAsync(
        Func<AssistantQuestion, IServerStreamWriter<AssistantAnswerPart>, Task> ask)
    {
        var builder = WebApplication.CreateBuilder();
        // The output folder holds the settings of a real service, which would add its ports.
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0,
            listen => listen.Protocols = HttpProtocols.Http2));
        builder.Services.AddGrpc();
        builder.Services.AddSingleton(ask);
        var app = builder.Build();
        app.MapGrpcService<FakeAssistant>();
        await app.StartAsync();
        return app;
    }

    private sealed class FakeAssistant(Func<AssistantQuestion, IServerStreamWriter<AssistantAnswerPart>, Task> ask)
        : AssistantGrpcService.AssistantGrpcServiceBase
    {
        public override Task Ask(AssistantQuestion request, IServerStreamWriter<AssistantAnswerPart> responseStream, ServerCallContext context) =>
            ask(request, responseStream);

        public override Task<AssistantActionResult> RunAction(AssistantActionRun request, ServerCallContext context) =>
            Task.FromResult(new AssistantActionResult
            {
                Message = $"{request.Operation} {request.Arguments} {request.Locale} {context.RequestHeaders.GetValue("authorization")?[..7]}"
            });
    }

    private static async Task<List<int>> CallRolesAsync(WebApplicationFactory<GatewayApi::Program> factory, params string[] forwardedFor)
    {
        using var client = factory.CreateClient();
        var statuses = new List<int>();
        foreach (var address in forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/roles");
            request.Headers.Add("X-Forwarded-For", address);
            statuses.Add((int)(await client.SendAsync(request)).StatusCode);
        }
        return statuses;
    }
}

internal sealed class AssistantGatewayWeb(
    string? remoteIp = null,
    string? trustedNetwork = null,
    string assistantAddress = "http://127.0.0.1:1") : WebApplicationFactory<GatewayApi::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Gateway:RateLimit:PermitLimit", "2");
        builder.UseSetting("Jwt:PublicKey", TestSecurityConfiguration.JwtPublicKey);
        builder.UseSetting("ServiceAddresses:Assistant", assistantAddress);
        builder.UseSetting("Observability:Enabled", "false");
        builder.UseSetting("Logging:LogLevel:Default", "Critical");
        if (trustedNetwork != null)
            builder.UseSetting("Gateway:TrustedProxyNetworks:0", trustedNetwork);
        if (remoteIp != null)
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IStartupFilter>(new RemoteIpFilter(IPAddress.Parse(remoteIp))));

        base.ConfigureWebHost(builder);
    }

    private sealed class RemoteIpFilter(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, continuation) =>
            {
                context.Connection.RemoteIpAddress = address;
                return continuation(context);
            });
            next(app);
        };
    }
}
