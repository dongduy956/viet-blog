using Auth.Application;
using Auth.Grpc.Services;
using Auth.Infrastructure;
using Auth.Infrastructure.Sinks;
using Auth.Infrastructure.Sinks.Avro;
using Contracts.Results;
using Contracts.Common;
using Contracts.Configurations;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Observability;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability("app-auth", enableGrpcHealthChecks: true);

// Infrastructure: DbContext, repositories, UoW, JWT
builder.Services.AddInfrastructure(builder.Configuration);

// Application services
builder.Services.AddApplicationServices(builder.Configuration);

// gRPC
builder.Services.AddGrpc(options =>
{
    options.Interceptors.Add<JwtValidationInterceptor>();
    options.Interceptors.Add<AuditInterceptor>();
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddOptions<ExportSourceOptions>()
    .BindConfiguration(ExportSourceOptions.SectionName)
    .Validate(
        options => options.ServiceKey.Length >= 32,
        "Exports:ServiceKey must contain at least 32 characters.")
    .ValidateOnStart();

if (builder.Configuration.GetValue<bool>("Worker"))
{
    builder.Services.AddScoped<IReaderNotificationSource, Auth.Application.Services.FollowerNotificationService>();
    builder.Services.AddHostedService<ReaderNotificationWorker>();
    builder.Services.AddDbSinkServices<RoleKafka>();
    builder.Services.AddKafkaSinkServices<
        RoleElsSink,
        EntityKey,
        Role>();
    builder.Services.AddDbSinkServices<UserKafka>();
    builder.Services.AddKafkaSinkServices<
        UserElsSink,
        EntityKey,
        UserSearch>();
}

var app = builder.Build();
app.MapAppObservability(enableGrpcHealthChecks: true);

app.MapGrpcService<AuthGrpcServiceImpl>();
app.MapGrpcService<PermissionGrpcServiceImpl>();
app.MapGrpcService<UserGrpcServiceImpl>();
app.MapGrpcService<UserExportGrpcServiceImpl>();
app.MapGrpcService<FollowerExportGrpcServiceImpl>();
app.MapGrpcService<AuditGrpcServiceImpl>();
app.MapGrpcService<RoleGrpcServiceImpl>();
app.MapGrpcService<RoleExportGrpcServiceImpl>();
app.MapGrpcService<AuthImportGrpcServiceImpl>();
app.MapGet("/health", () => Results.Ok(ServiceResult.Success(new { status = "healthy", service = "auth" })));

app.Run();
