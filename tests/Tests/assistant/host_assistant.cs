extern alias AssistantGrpc;
using System.ComponentModel;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Assistant.Application.Ai;
using Assistant.Application.Chat;
using Assistant.Application.Tools;
using Assistant.Application.Tools.Admin;
using Contracts.Protos.Assistant;
using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Contracts.Protos.Media;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Contracts.Protos.Reporting;
using Contracts.Results;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Grpc.Health.V1;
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

/// <summary>Runs the real Assistant host against in-process fakes of the other services and a scripted model.</summary>
public class host_assistant : IDisposable
{
    public readonly WebApplicationFactory<AssistantGrpc::Program> Host;
    public HttpClient Client { get; }
    public FakePostService Post { get; } = new();
    public FakeBackend Backend { get; } = new();
    public ScriptedChatClient Model { get; } = new();
    public TestTimeProvider Time { get; } = new();
    public TestOnlyTools.CallCounter SecretCalls { get; } = new();
    public AssistantOptions Options => Host.Services.GetRequiredService<IOptions<AssistantOptions>>().Value;
    public AiOptions AiOptions => Host.Services.GetRequiredService<IOptions<AiOptions>>().Value;

    private readonly WebApplication postHost;

    public host_assistant()
    {
        AssistantWeb? host = null;
        postHost = CreateBackendHost();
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
        Backend.Reset();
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

    public static readonly string[] AllPermissions =
    [
        "short_links:15", "posts:31", "categories:15", "tags:15", "series:15", "media:15", "comments:15", "users:15", "roles:15",
        "notifications:15", "settings:15"
    ];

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

    private WebApplication CreateBackendHost()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddGrpc(options => options.Interceptors.Add<FakeBackend>());
        builder.Services.AddSingleton(Post);
        builder.Services.AddSingleton(Backend);
        var app = builder.Build();
        app.MapGrpcService<FakePostService>();
        app.MapGrpcService<FakeAuth>();
        app.MapGrpcService<FakeUsers>();
        app.MapGrpcService<FakeRoles>();
        app.MapGrpcService<FakePermissions>();
        app.MapGrpcService<FakeCategories>();
        app.MapGrpcService<FakeTags>();
        app.MapGrpcService<FakeSeries>();
        app.MapGrpcService<FakeShortLinks>();
        app.MapGrpcService<FakeMedia>();
        app.MapGrpcService<FakeNotifications>();
        app.MapGrpcService<FakeJobs>();
        app.MapGrpcService<FakeReporting>();
        app.MapGrpcService<FakeHealth>();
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
        foreach (var service in SystemTools.CheckedServices)
            builder.UseSetting($"ServiceAddresses:{service}", "http://localhost");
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
            string[] clients =
            [
                nameof(AuthGrpcService.AuthGrpcServiceClient), nameof(UserGrpcService.UserGrpcServiceClient),
                nameof(RoleGrpcService.RoleGrpcServiceClient), nameof(PermissionGrpcService.PermissionGrpcServiceClient),
                nameof(PostGrpcService.PostGrpcServiceClient), nameof(CategoryGrpcService.CategoryGrpcServiceClient),
                nameof(TagGrpcService.TagGrpcServiceClient), nameof(SeriesGrpcService.SeriesGrpcServiceClient),
                nameof(ShortLinkGrpcService.ShortLinkGrpcServiceClient),
                nameof(MediaGrpcService.MediaGrpcServiceClient), nameof(NotificationGrpcService.NotificationGrpcServiceClient),
                nameof(JobGrpcService.JobGrpcServiceClient), nameof(ReportingGrpcService.ReportingGrpcServiceClient),
                .. SystemTools.CheckedServices.Select(SystemTools.HealthClientName)
            ];
            foreach (var client in clients)
                services.AddHttpClient(client).ConfigurePrimaryHttpMessageHandler(() => postHost.GetTestServer().CreateHandler());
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

/// <summary>Answers every RPC with what a test prepared, or an empty message, and remembers what was asked.</summary>
public sealed class FakeBackend : Interceptor
{
    private static readonly string[] HandledByFakePost = ["ListPublicPosts", "ListMostViewedPosts"];
    private readonly Dictionary<string, Func<IMessage, IMessage>> answers = [];
    private readonly List<IMessage> requests = [];

    /// <summary>Used for RPCs without a prepared answer.</summary>
    public Action<IMessage>? Fill { get; set; }

    public void On<TRequest>(string method, Func<TRequest, IMessage> answer) where TRequest : IMessage =>
        answers[method] = request => answer((TRequest)request);

    public void On(string method, IMessage answer) => answers[method] = _ => answer;

    public IReadOnlyList<IMessage> Requests => requests;

    /// <summary>What the last call was authorized with.</summary>
    public string? Authorization { get; private set; }

    public T Sent<T>() => Assert.Single(requests.OfType<T>());

    public int CountOf<T>() => requests.OfType<T>().Count();

    public void Reset()
    {
        answers.Clear();
        Fill = null;
        lock (requests) requests.Clear();
    }

    public override Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request, ServerCallContext context, UnaryServerMethod<TRequest, TResponse> continuation)
    {
        lock (requests) requests.Add((IMessage)request);
        Authorization = context.RequestHeaders.GetValue("authorization");
        var method = context.Method.Split('/')[^1];
        if (answers.TryGetValue(method, out var answer)) return Task.FromResult((TResponse)answer((IMessage)request));
        if (Fill == null && HandledByFakePost.Contains(method)) return continuation(request, context);
        var response = Activator.CreateInstance<TResponse>();
        Fill?.Invoke((IMessage)response);
        return Task.FromResult(response);
    }
}

public sealed class FakeAuth : AuthGrpcService.AuthGrpcServiceBase;
public sealed class FakeUsers : UserGrpcService.UserGrpcServiceBase;
public sealed class FakeRoles : RoleGrpcService.RoleGrpcServiceBase;
public sealed class FakePermissions : PermissionGrpcService.PermissionGrpcServiceBase;
public sealed class FakeCategories : CategoryGrpcService.CategoryGrpcServiceBase;
public sealed class FakeTags : TagGrpcService.TagGrpcServiceBase;
public sealed class FakeShortLinks : ShortLinkGrpcService.ShortLinkGrpcServiceBase;
public sealed class FakeSeries : SeriesGrpcService.SeriesGrpcServiceBase;
public sealed class FakeMedia : MediaGrpcService.MediaGrpcServiceBase;
public sealed class FakeNotifications : NotificationGrpcService.NotificationGrpcServiceBase;
public sealed class FakeJobs : JobGrpcService.JobGrpcServiceBase;
public sealed class FakeReporting : ReportingGrpcService.ReportingGrpcServiceBase;
public sealed class FakeHealth : Health.HealthBase;
