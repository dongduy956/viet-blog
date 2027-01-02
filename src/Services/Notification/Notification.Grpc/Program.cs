using Contracts.Common;
using Contracts.Configurations;
using Contracts.Results;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Notification.Application;
using Notification.Grpc.Services;
using Notification.Infrastructure;
using Notification.Infrastructure.Sinks;
using Notification.Infrastructure.Sinks.Avro;
using Observability;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability("app-notification", enableGrpcHealthChecks: true);
var telegramPollingEnabled = builder.Configuration.GetValue(
    "Telegram:PollingEnabled",
    true);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddGrpc(options =>
{
    options.Interceptors.Add<JwtValidationInterceptor>();
    options.Interceptors.Add<AuditInterceptor>();
});
builder.Services.AddRemoteAuditTrail(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.Configure<GrpcOptions>(builder.Configuration.GetSection(GrpcOptions.SectionName));
builder.Services.AddScoped<IExportRelationResolver, ExportRelationResolver>();
builder.Services.AddSingleton<ISiteSettingsReader, SiteSettingsReader>();
builder.Services.AddOptions<ExportSourceOptions>()
    .BindConfiguration(ExportSourceOptions.SectionName)
    .Validate(
        options => options.ServiceKey.Length >= 32,
        "Exports:ServiceKey must contain at least 32 characters.")
    .ValidateOnStart();
builder.Services.AddSingleton<TelegramUpdateProcessor>();
if (builder.Configuration.GetValue<bool>("Worker"))
{
    if (telegramPollingEnabled)
        builder.Services.AddHostedService<TelegramPollingWorker>();
    builder.Services.AddDbSinkServices<NewsletterSubscriptionKafka>();
    builder.Services.AddKafkaSinkServices<
        NewsletterSubscriptionElsSink,
        EntityKey,
        NewsletterSubscription>();
    builder.Services.AddDbSinkServices<TelegramSubscriptionKafka>();
    builder.Services.AddKafkaSinkServices<
        TelegramSubscriptionElsSink,
        EntityKey,
        TelegramSubscription>();
}

var app = builder.Build();
app.MapAppObservability(enableGrpcHealthChecks: true);
app.MapGrpcService<NotificationGrpcServiceImpl>();
app.MapGrpcService<NotificationExportGrpcServiceImpl>();
app.MapBroadcastTracking();
if (!telegramPollingEnabled) app.MapTelegramWebhook();
app.MapGet("/health", () => Results.Ok(ServiceResult.Success(new { status = "healthy", service = "notification" })));

app.Run();

public partial class Program { }
