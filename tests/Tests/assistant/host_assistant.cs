extern alias AssistantGrpc;
using System.ComponentModel;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Assistant.Application.Ai;
using Assistant.Application.Chat;
using Assistant.Application.Tools;
using Contracts.Protos.Assistant;
using Contracts.Protos.Post;
using Contracts.Results;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;

namespace Tests;

[CollectionDefinition("assistant_api")]
public class host_assistant_collection : ICollectionFixture<host_assistant> { }

/// <summary>Runs the real Assistant host against an in-process Post service and a scripted model.</summary>
public class host_assistant : IDisposable
{
    public readonly WebApplicationFactory<AssistantGrpc::Program> Host;
    public HttpClient Client { get; }
    public FakePostService Post { get; } = new();
    public ScriptedChatClient Model { get; } = new();
    public TestTimeProvider Time { get; } = new();
    public TestOnlyTools.CallCounter SecretCalls { get; } = new();
    public AssistantOptions Options => Host.Services.GetRequiredService<IOptions<AssistantOptions>>().Value;
    public AiOptions AiOptions => Host.Services.GetRequiredService<IOptions<AiOptions>>().Value;

    private readonly WebApplication postHost;

    public host_assistant()
    {
        AssistantWeb? host = null;
        postHost = CreatePostHost();
        try
        {
            postHost.StartAsync().GetAwaiter().GetResult();
            host = new AssistantWeb(postHost, Model, Time, SecretCalls);
            var client = host.CreateClient();
            Host = host;
            Client = client;
        }
        catch
        {
            try
            {
                host?.Dispose();
            }
            finally
            {
                postHost.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            throw;
        }
    }

    /// <summary>Returns the shared host to its starting state, so no test sees what another one did.</summary>
    public Task ResetAsync()
    {
        Post.Reset();
        Model.Reset();
        Time.Reset();
        SecretCalls.Count = 0;
        Options.Enabled = true;
        Options.DailyQuestionLimit = 200;
        Options.TimeoutSeconds = 40;
        AiOptions.ApiKey = AssistantWeb.ApiKey;
        return Task.CompletedTask;
    }

    public AssistantGrpcService.AssistantGrpcServiceClient CreateGrpcClient() =>
        new(GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpHandler = Host.Server.CreateHandler()
        }));

    public async Task<McpClient> ConnectAsync(string? token = null, string locale = "vi")
    {
        var headers = new Dictionary<string, string> { ["Accept-Language"] = locale };
        if (token != null) headers["Authorization"] = $"Bearer {token}";
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri("http://localhost/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
                AdditionalHeaders = headers
            },
            Host.CreateClient(), ownsHttpClient: true);
        return await McpClient.CreateAsync(transport);
    }

    public static string CreateToken(params string[] permissions) => CreateToken(TimeSpan.FromMinutes(5), permissions);

    public static string CreateToken(TimeSpan lifetime, params string[] permissions)
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(TestSecurityConfiguration.JwtPrivateKey);
        var claims = permissions.Select(permission => new Claim("perm", permission))
            .Append(new Claim(ClaimTypes.NameIdentifier, "42"));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "app-auth", "app-services", claims,
            expires: DateTime.UtcNow.Add(lifetime),
            signingCredentials: new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256)));
    }

    public void Dispose()
    {
        try
        {
            Client.Dispose();
            Host.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        finally
        {
            postHost.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    private WebApplication CreatePostHost()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddGrpc();
        builder.Services.AddSingleton(Post);
        var app = builder.Build();
        app.MapGrpcService<FakePostService>();
        return app;
    }
}

internal class AssistantWeb(
    WebApplication postHost,
    ScriptedChatClient model,
    TestTimeProvider time,
    TestOnlyTools.CallCounter secretCalls) : WebApplicationFactory<AssistantGrpc::Program>
{
    public const string ApiKey = "test-key";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Jwt:PublicKey", TestSecurityConfiguration.JwtPublicKey);
        builder.UseSetting("ServiceAddresses:Post", "http://localhost");
        builder.UseSetting("Assistant:Enabled", "true");
        builder.UseSetting("Assistant:McpEndpoint", "http://localhost/mcp");
        builder.UseSetting("Ai:Provider", AiOptions.Gemini);
        builder.UseSetting("Ai:ApiKey", ApiKey);
        builder.UseSetting("Observability:Enabled", "false");
        builder.UseSetting("Logging:LogLevel:Default", "Critical");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IChatClient>();
            services.AddSingleton<IChatClient>(model);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(time);
            services.AddSingleton(secretCalls);
            services.AddMcpServer().WithTools<TestOnlyTools>();
            services.AddHttpClient(nameof(PostGrpcService.PostGrpcServiceClient))
                .ConfigurePrimaryHttpMessageHandler(() => postHost.GetTestServer().CreateHandler());
            services.AddHttpClient(McpToolSessionFactory.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler());
        });

        base.ConfigureWebHost(builder);
    }
}

public sealed class TestTimeProvider : TimeProvider
{
    // Already the next day, and the next year, in Vietnam.
    private static readonly DateTimeOffset Start = new(2026, 12, 31, 23, 0, 0, TimeSpan.Zero);

    public DateTimeOffset Now { get; set; } = Start;

    public void Reset() => Now = Start;

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Stands in for a future admin tool, so permissions and extensibility are proven without shipping one.</summary>
[McpServerToolType]
public sealed class TestOnlyTools(TestOnlyTools.CallCounter calls)
{
    public sealed class CallCounter
    {
        public int Count;
    }

    [McpServerTool(Name = "test_secret", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("posts", 1)]
    [Description("Protected figures used by tests.")]
    public ToolResult<string> Secret()
    {
        Interlocked.Increment(ref calls.Count);
        return new ToolResult<string>(["protected-figure"], []);
    }
}

public sealed class FakePostService : PostGrpcService.PostGrpcServiceBase
{
    public List<PublicPostParams> ListRequests { get; } = [];
    public List<MostViewedPostsQuery> RankingRequests { get; } = [];
    public string? Authorization { get; private set; }
    public List<PostDto> Posts { get; set; } = [];
    public List<RankedPost> Ranked { get; set; } = [];
    public string? FailWith { get; set; }

    public void Reset()
    {
        ListRequests.Clear();
        RankingRequests.Clear();
        Authorization = null;
        Posts = [];
        Ranked = [];
        FailWith = null;
    }

    public override Task<PostCatalog> ListPublicPosts(PublicPostParams request, ServerCallContext context)
    {
        Record(context);
        lock (ListRequests) ListRequests.Add(request);
        return Task.FromResult(ServiceResult<PostCatalog>.Success(new PostCatalog { Posts = { Posts } })
            .ToGrpcResponse(response => response));
    }

    public override Task<MostViewedPosts> ListMostViewedPosts(MostViewedPostsQuery request, ServerCallContext context)
    {
        Record(context);
        lock (RankingRequests) RankingRequests.Add(request);
        return Task.FromResult(ServiceResult<MostViewedPosts>.Success(new MostViewedPosts { Posts = { Ranked } })
            .ToGrpcResponse(response => response));
    }

    private void Record(ServerCallContext context)
    {
        Authorization = context.RequestHeaders.GetValue("authorization");
        if (FailWith != null) throw new RpcException(new Status(StatusCode.Internal, FailWith));
    }
}
