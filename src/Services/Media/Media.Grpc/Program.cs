using Contracts.Results;
using Media.Application;
using Contracts.Common;
using Media.Grpc.Services;
using Media.Infrastructure;
using Media.Infrastructure.Configurations;
using Media.Infrastructure.Sinks;
using Kafka.Sink;
using Observability;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability("app-media", enableGrpcHealthChecks: true);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddGrpc(options =>
{
    options.Interceptors.Add<JwtValidationInterceptor>();
    options.Interceptors.Add<AuditInterceptor>();
    options.MaxReceiveMessageSize = 24 * 1024 * 1024;
});
builder.Services.AddRemoteAuditTrail(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

if (builder.Configuration.GetValue<bool>("Worker"))
    builder.Services.AddDbSinkServices<MediaFileKafka>();

var storageOptions = builder.Configuration
    .GetSection(StorageOptions.SectionName)
    .Get<StorageOptions>() ?? new StorageOptions();
var uploadsPath = storageOptions.ResolveLocalPath();
Directory.CreateDirectory(uploadsPath);

var app = builder.Build();
app.MapAppObservability(enableGrpcHealthChecks: true);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads"
});

app.MapGrpcService<MediaGrpcServiceImpl>();
app.MapGet("/health", () => Results.Ok(ServiceResult.Success(new { status = "healthy", service = "media" })));

app.Run();
