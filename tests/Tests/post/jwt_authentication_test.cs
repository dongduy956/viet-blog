using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Contracts.Common;
using Contracts.Configurations;
using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

public class jwt_authentication_test
{
    [Fact]
    public async Task post_jwt_validation_accepts_tokens_issued_by_app_auth()
    {
        var jwtOptions = LoadPostJwtOptions();
        using var rsa = RSA.Create(2048);

        var interceptor = new JwtValidationInterceptor(rsa, Options.Create(jwtOptions));
        var token = CreateToken(rsa, issuer: "app-auth", audience: "app-services");
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Authorization = $"Bearer {token}";

        var callContext = new TestServerCallContext(httpContext);

        var result = await interceptor.UnaryServerHandler(
            new object(),
            callContext,
            (_, _) => Task.FromResult("accepted"));

        Assert.Equal("accepted", result);
        Assert.Equal("42", httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value);
    }

    [Theory]
    [InlineData("/post.PostGrpcService/ListPosts")]
    [InlineData("/post.postgrpcservice/listposts")]
    [InlineData("/post.PostGrpcService/ListPosts/")]
    public async Task protected_grpc_method_rejects_a_missing_token(string method)
    {
        var jwtOptions = LoadPostJwtOptions();
        using var rsa = RSA.Create(2048);
        var interceptor = new JwtValidationInterceptor(rsa, Options.Create(jwtOptions));
        var continuationCalled = false;

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            interceptor.UnaryServerHandler(
                new object(),
                new TestServerCallContext(
                    new DefaultHttpContext(),
                    method),
                (_, _) =>
                {
                    continuationCalled = true;
                    return Task.FromResult("accepted");
                }));

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
        Assert.False(continuationCalled);
    }

    [Fact]
    public async Task protected_grpc_method_rejects_a_token_without_the_required_permission()
    {
        var jwtOptions = LoadPostJwtOptions();
        using var rsa = RSA.Create(2048);
        var interceptor = new JwtValidationInterceptor(rsa, Options.Create(jwtOptions));
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Authorization =
            $"Bearer {CreateToken(rsa, jwtOptions.Issuer, jwtOptions.Audience)}";

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            interceptor.UnaryServerHandler(
                new object(),
                new TestServerCallContext(
                    httpContext,
                    "/post.PostGrpcService/ListPosts"),
                (_, _) => Task.FromResult("accepted")));

        Assert.Equal(StatusCode.PermissionDenied, exception.StatusCode);
    }

    [Fact]
    public async Task protected_grpc_method_accepts_the_required_permission()
    {
        var jwtOptions = LoadPostJwtOptions();
        using var rsa = RSA.Create(2048);
        var interceptor = new JwtValidationInterceptor(rsa, Options.Create(jwtOptions));
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Authorization =
            $"Bearer {CreateToken(rsa, jwtOptions.Issuer, jwtOptions.Audience, "posts:1")}";

        var result = await interceptor.UnaryServerHandler(
            new object(),
            new TestServerCallContext(
                httpContext,
                "/post.PostGrpcService/ListPosts"),
            (_, _) => Task.FromResult("accepted"));

        Assert.Equal("accepted", result);
    }

    // These methods also answer calls that do not come through the Gateway.
    [Theory]
    [InlineData("ListAdminComments", "comments:1")]
    [InlineData("UpdateCommentStatus", "comments:4")]
    [InlineData("UpdateCommentStatuses", "comments:4")]
    [InlineData("DeleteComment", "comments:8")]
    [InlineData("DeleteComments", "comments:8")]
    [InlineData("GetReadingReport", "posts:1")]
    public async Task staff_method_needs_its_own_permission(string method, string permission)
    {
        var jwtOptions = LoadPostJwtOptions();
        using var rsa = RSA.Create(2048);
        var interceptor = new JwtValidationInterceptor(rsa, Options.Create(jwtOptions));
        Task<string> Call(params string[] permissions)
        {
            var httpContext = new DefaultHttpContext();
            httpContext.Request.Headers.Authorization =
                $"Bearer {CreateToken(rsa, jwtOptions.Issuer, jwtOptions.Audience, permissions)}";
            return interceptor.UnaryServerHandler(new object(),
                new TestServerCallContext(httpContext, $"/post.PostGrpcService/{method}"),
                (_, _) => Task.FromResult("accepted"));
        }

        var refused = await Assert.ThrowsAsync<RpcException>(() => Call("tags:31"));

        Assert.Equal(StatusCode.PermissionDenied, refused.StatusCode);
        Assert.Equal("accepted", await Call(permission));
    }

    private static JwtOptions LoadPostJwtOptions()
    {
        var root = FindRepositoryRoot();
        var appsettingsPath = Path.Combine(
            root,
            "src",
            "Services",
            "Post",
            "Post.Grpc",
            "appsettings.json");

        using var document = JsonDocument.Parse(File.ReadAllText(appsettingsPath));
        var jwt = document.RootElement.GetProperty("Jwt");

        return new JwtOptions
        {
            Issuer = jwt.GetProperty("Issuer").GetString()!,
            Audience = jwt.GetProperty("Audience").GetString()!
        };
    }

    private static string CreateToken(
        RSA rsa,
        string issuer,
        string audience,
        params string[] permissions)
    {
        var credentials = new SigningCredentials(
            new RsaSecurityKey(rsa),
            SecurityAlgorithms.RsaSha256);

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "42") };
        claims.AddRange(permissions.Select(permission => new Claim("perm", permission)));

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "App.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root.");
    }

    private sealed class TestServerCallContext : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly Dictionary<object, object> _userState = [];
        private readonly string method;

        public TestServerCallContext(HttpContext httpContext, string method = "test")
        {
            this.method = method;
            _userState["__HttpContext"] = httpContext;
        }

        protected override string MethodCore => method;
        protected override string HostCore => "localhost";
        protected override string PeerCore => "localhost";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore => _requestHeaders;
        protected override CancellationToken CancellationTokenCore => CancellationToken.None;
        protected override Metadata ResponseTrailersCore => _responseTrailers;
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => new(
            string.Empty,
            new Dictionary<string, List<AuthProperty>>());
        protected override IDictionary<object, object> UserStateCore => _userState;

        protected override ContextPropagationToken CreatePropagationTokenCore(
            ContextPropagationOptions? options) => throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) =>
            Task.CompletedTask;
    }
}
