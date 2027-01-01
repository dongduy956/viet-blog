using System.Net;
using Auth.Infrastructure.Services;
using Contracts.Configurations;
using Contracts.Protos.Media;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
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

        await using var app = builder.Build();
        app.MapGrpcService<CaptureMediaService>();
        await app.StartAsync();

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

    private sealed class CaptureMediaService : MediaGrpcService.MediaGrpcServiceBase
    {
        public string? Authorization { get; private set; }
        public string? UploadServiceKey { get; private set; }

        public override Task<UploadedFile> UploadFile(FileUpload request, ServerCallContext context)
        {
            Authorization = context.RequestHeaders.GetValue("authorization");
            UploadServiceKey = context.RequestHeaders.GetValue(
                MediaUploadAuthorizationOptions.KeyHeader);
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
