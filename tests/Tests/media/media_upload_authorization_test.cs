extern alias MediaGrpc;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Media;
using Media.Application.Interfaces;
using Media.Infrastructure.Persistence;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using MediaGrpc::Media.Grpc.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Tests;

[Collection("media_api")]
public class media_upload_authorization_test(host_media host)
{
    private const int MaxFileSize = 20 * 1024 * 1024;

    [Fact]
    public async Task upload_accepts_exact_twenty_mebibytes_over_grpc()
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(TestSecurityConfiguration.JwtPrivateKey);
        var signingKey = new RsaSecurityKey(rsa)
        {
            CryptoProviderFactory = new CryptoProviderFactory
            {
                CacheSignatureProviders = false
            }
        };
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256);
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "app-auth",
            audience: "app-services",
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, "77"),
                new Claim("perm", "media:2")
            ],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials));

        using var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
        {
            HttpHandler = host.Host.Server.CreateHandler(),
            MaxSendMessageSize = 24 * 1024 * 1024
        });
        var client = new MediaGrpcService.MediaGrpcServiceClient(channel);
        using var call = client.UploadFileAsync(
            new FileUpload
            {
                FileContent = ByteString.CopyFrom(new byte[MaxFileSize]),
                FileName = $"boundary-{Guid.NewGuid():N}.pdf",
                MimeType = "application/pdf"
            },
            new CallOptions(new Metadata { { "Authorization", $"Bearer {token}" } }));

        var response = await call.ResponseAsync;

        Assert.True(response.Id > 0);
        Assert.Equal(MaxFileSize, response.FileSize);
        await using var scope = host.Host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var saved = await database.MediaFiles.SingleAsync(file => file.Id == response.Id);
        Assert.Equal(MaxFileSize, saved.FileSize);
        Assert.True(File.Exists(Path.Combine(host.StoragePath, saved.StorageKey)));
    }

    [Fact]
    public async Task trusted_auth_service_can_upload_a_registration_avatar()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var application = scope.ServiceProvider.GetRequiredService<IMediaApplicationService>();
        var database = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var service = CreateService(application, new FakeCurrentUser(false, false));
        var uploaderId = DateTime.UtcNow.Ticks;

        var response = await service.UploadFile(new FileUpload
        {
            FileContent = ByteString.CopyFrom([1, 2, 3]),
            FileName = $"avatar-{Guid.NewGuid():N}.png",
            MimeType = "image/png",
            UploaderId = uploaderId
        }, new TestServerCallContext(new Metadata
        {
            {
                MediaUploadAuthorizationOptions.KeyHeader,
                TestSecurityConfiguration.MediaUploadServiceKey
            }
        }));

        Assert.True(response.Id > 0);
        var saved = await database.MediaFiles.SingleAsync(file => file.Id == response.Id);
        Assert.Equal(uploaderId, saved.UploaderId);
    }

    [Fact]
    public async Task anonymous_upload_without_the_auth_service_key_is_rejected()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var application = scope.ServiceProvider.GetRequiredService<IMediaApplicationService>();
        var service = CreateService(application, new FakeCurrentUser(false, false));

        var response = await service.UploadFile(new FileUpload
        {
            FileContent = ByteString.CopyFrom([1, 2, 3]),
            FileName = $"avatar-{Guid.NewGuid():N}.png",
            MimeType = "image/png",
            UploaderId = DateTime.UtcNow.Ticks
        }, new TestServerCallContext());

        Assert.NotNull(response.Result);
        Assert.False(response.Result.Success);
        Assert.Equal(401, response.Result.StatusCode);
    }

    [Fact]
    public async Task trusted_auth_service_key_allows_an_authenticated_caller_without_media_permission()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var application = scope.ServiceProvider.GetRequiredService<IMediaApplicationService>();
        var database = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var service = CreateService(application, new FakeCurrentUser(true, false));
        var uploaderId = DateTime.UtcNow.Ticks;

        var response = await service.UploadFile(new FileUpload
        {
            FileContent = ByteString.CopyFrom([1, 2, 3]),
            FileName = $"avatar-{Guid.NewGuid():N}.png",
            MimeType = "image/png",
            UploaderId = uploaderId
        }, new TestServerCallContext(new Metadata
        {
            {
                MediaUploadAuthorizationOptions.KeyHeader,
                TestSecurityConfiguration.MediaUploadServiceKey
            }
        }));

        Assert.True(response.Id > 0);
        var saved = await database.MediaFiles.SingleAsync(file => file.Id == response.Id);
        Assert.Equal(uploaderId, saved.UploaderId);
    }

    [Fact]
    public async Task authenticated_user_without_media_permission_is_rejected()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        var application = scope.ServiceProvider.GetRequiredService<IMediaApplicationService>();
        var service = CreateService(application, new FakeCurrentUser(true, false));

        var response = await service.UploadFile(new FileUpload
        {
            FileContent = ByteString.CopyFrom([1, 2, 3]),
            FileName = $"avatar-{Guid.NewGuid():N}.png",
            MimeType = "image/png",
            UploaderId = DateTime.UtcNow.Ticks
        }, new TestServerCallContext());

        Assert.NotNull(response.Result);
        Assert.False(response.Result.Success);
        Assert.Equal(403, response.Result.StatusCode);
        Assert.Contains(response.Result.Errors, error => error.Message == "Insufficient permissions");
    }

    private static MediaGrpcServiceImpl CreateService(
        IMediaApplicationService application,
        ICurrentUser currentUser) =>
        new(
            application,
            currentUser,
            Options.Create(new MediaUploadAuthorizationOptions
            {
                ServiceKey = TestSecurityConfiguration.MediaUploadServiceKey
            }));

    private sealed class FakeCurrentUser(bool isAuthenticated, bool canCreateMedia) : ICurrentUser
    {
        public bool IsAuthenticated => isAuthenticated;
        public long UserId => 77;
        public string Username => string.Empty;
        public string DisplayName => string.Empty;
        public string? Email => null;
        public bool GrantAllPermissions => false;
        public IReadOnlyCollection<string> Permissions => [];
        public ClaimsPrincipal Principal => new();
        public bool HasPermission(string permission) => canCreateMedia && permission == "media:2";
        public bool HasClaim(string type, string value) => false;
    }

    private sealed class TestServerCallContext : ServerCallContext
    {
        private readonly Metadata requestHeaders;
        private readonly Metadata responseTrailers = [];
        private readonly Dictionary<object, object> userState = [];

        public TestServerCallContext(Metadata? requestHeaders = null)
        {
            this.requestHeaders = requestHeaders ?? [];
        }

        protected override string MethodCore => "test";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "localhost";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore => requestHeaders;
        protected override CancellationToken CancellationTokenCore => CancellationToken.None;
        protected override Metadata ResponseTrailersCore => responseTrailers;
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => new(string.Empty, []);
        protected override IDictionary<object, object> UserStateCore => userState;
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
