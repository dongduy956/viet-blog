using System.Net;
using Auth.Domain.Interfaces;
using Auth.Infrastructure.Services;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Contracts.Protos.Media;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tests;

[Collection("api")]
public class media_grpc_client_test(host_auth host)
{
    [Fact]
    public async Task upload_avatar_forwards_authorization_header()
    {
        await using var scope = host.Host.Services.CreateAsyncScope();
        await using var app = await StartMediaAsync();

        var httpContextAccessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        var previousContext = httpContextAccessor.HttpContext;
        httpContextAccessor.HttpContext = new DefaultHttpContext();
        httpContextAccessor.HttpContext.Request.Headers.Authorization = "Bearer test-token";

        var client = new MediaGrpcClientService(
            Options.Create(new GrpcOptions
            {
                Media = app.Urls.First(url => !url.EndsWith(":0"))
            }),
            Options.Create(new MediaUploadAuthorizationOptions
            {
                ServiceKey = TestSecurityConfiguration.MediaUploadServiceKey
            }),
            httpContextAccessor);

        try
        {
            await client.UploadAvatarAsync([1, 2, 3], "avatar.jpg", "image/jpeg", 42);

            var capture = app.Services.GetRequiredService<CaptureMediaService>();
            Assert.Equal("Bearer test-token", capture.Authorization);
            Assert.Equal(
                TestSecurityConfiguration.MediaUploadServiceKey,
                capture.UploadServiceKey);
        }
        finally
        {
            httpContextAccessor.HttpContext = previousContext;
            await app.StopAsync();
        }
    }

    // The admin form does not send who is uploading, and Media refuses a file without an owner.
    [Fact]
    public async Task avatar_of_another_account_belongs_to_the_person_who_uploads_it()
    {
        await using var app = await StartMediaAsync();
        var capture = app.Services.GetRequiredService<CaptureMediaService>();
        var options = host.Host.Services.GetRequiredService<IOptions<GrpcOptions>>().Value;
        var previousMedia = options.Media;
        options.Media = app.Urls.First(url => !url.EndsWith(":0"));
        try
        {
            var users = new UserGrpcService.UserGrpcServiceClient(GrpcChannel.ForAddress("http://localhost",
                new GrpcChannelOptions { HttpHandler = host.Host.Server.CreateHandler() }));
            var suffix = Guid.NewGuid().ToString("N")[..12];
            var avatar = ByteString.CopyFrom(1, 2, 3);

            var created = await users.CreateUserAsync(new UserCreation
            {
                Email = $"{suffix}@x.com", Username = $"u_{suffix}", DisplayName = "Avatar", Password = "Password123!",
                AvatarFileContent = avatar, AvatarFileName = "a.png", AvatarMimeType = "image/png"
            }, TestAccessToken.Headers("users:2"));
            Assert.Null(created.Result);
            Assert.Equal(TestAccessToken.UserId, capture.UploaderId);

            var updated = await users.UpdateUserAsync(new UserUpdate
            {
                Id = created.Id, IsActive = true, ActorId = 7,
                AvatarFileContent = avatar, AvatarFileName = "a.png", AvatarMimeType = "image/png"
            }, TestAccessToken.Headers("users:4"));
            Assert.Null(updated.Result);
            Assert.Equal(TestAccessToken.UserId, capture.UploaderId);

            // A refused picture must not replace the current one with an empty file.
            capture.Refuse = true;
            var refused = await users.UpdateUserAsync(new UserUpdate
            {
                Id = created.Id, IsActive = true, ActorId = 7,
                AvatarFileContent = avatar, AvatarFileName = "a.png", AvatarMimeType = "image/png"
            }, TestAccessToken.Headers("users:4"));
            Assert.False(refused.Result.Success);
            await using var scope = host.Host.Services.CreateAsyncScope();
            var saved = await scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>().Users.GetByIdAsync(created.Id);
            Assert.Equal(1, saved?.AvatarMediaId);
        }
        finally
        {
            options.Media = previousMedia;
            await app.StopAsync();
        }
    }

    private static async Task<WebApplication> StartMediaAsync()
    {
        var builder = WebApplication.CreateBuilder();
        // The output folder holds the settings of a real service, which would add its ports.
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.WebHost.ConfigureKestrel(options =>
            options.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http2));
        builder.Services.AddGrpc();
        builder.Services.AddSingleton<CaptureMediaService>();

        var app = builder.Build();
        app.MapGrpcService<CaptureMediaService>();
        await app.StartAsync();
        return app;
    }

    private sealed class CaptureMediaService : MediaGrpcService.MediaGrpcServiceBase
    {
        public string? Authorization { get; private set; }
        public string? UploadServiceKey { get; private set; }
        public long UploaderId { get; private set; }
        public bool Refuse { get; set; }

        public override Task<FileDetail> GetFile(FileLookup request, ServerCallContext context) =>
            Task.FromResult(new FileDetail());

        public override Task<UploadedFile> UploadFile(FileUpload request, ServerCallContext context)
        {
            Authorization = context.RequestHeaders.GetValue("authorization");
            UploadServiceKey = context.RequestHeaders.GetValue(
                MediaUploadAuthorizationOptions.KeyHeader);
            UploaderId = request.UploaderId;
            if (Refuse)
                return Task.FromResult(new UploadedFile
                {
                    Result = new Contracts.Protos.Common.ResponseResult { Success = false, StatusCode = 503 }
                });
            return Task.FromResult(new UploadedFile
            {
                Id = 1,
                Url = "/uploads/avatar.jpg",
                FileName = request.FileName,
                MimeType = request.MimeType,
                FileSize = request.FileContent.Length
            });
        }
    }
}
