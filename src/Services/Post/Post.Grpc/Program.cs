using Contracts.Results;
using Contracts.Common;
using Kafka.Sink;
using Post.Infrastructure.Sinks;
using Contracts.Configurations;
using Post.Application;
using Post.Application.Services;
using Post.Grpc.Services;
using Post.Infrastructure;
using Observability;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability("app-post", enableGrpcHealthChecks: true);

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

if (builder.Configuration.GetValue<bool>("Worker"))
{
    builder.Services.AddScoped<IReaderNotificationSource, ReaderNotificationService>();
    builder.Services.AddHostedService<ReaderNotificationWorker>();
    builder.Services.AddDbSinkServices<PostKafka>();
    builder.Services.AddDbSinkServices<CommentKafka>();
    builder.Services.AddDbSinkServices<PostViewKafka>();
    builder.Services.AddDbSinkServices<CategoryKafka>();
    builder.Services.AddDbSinkServices<SeriesKafka>();
    builder.Services.AddDbSinkServices<TagKafka>();
    builder.Services.AddDbSinkServices<ShortLinkKafka>();
    builder.Services.AddDbSinkServices<ShortLinkClickKafka>();
    builder.Services.AddKafkaSinkServices<PostElsSink, Kafka.Sink.Serialization.Avro.EntityKey, Post.Infrastructure.Sinks.Avro.PostSearch>();
    builder.Services.AddKafkaSinkServices<CategoryElsSink, Kafka.Sink.Serialization.Avro.EntityKey, Post.Infrastructure.Sinks.Avro.CategorySearch>();
    builder.Services.AddKafkaSinkServices<SeriesElsSink, Kafka.Sink.Serialization.Avro.EntityKey, Post.Infrastructure.Sinks.Avro.SeriesSearch>();
    builder.Services.AddKafkaSinkServices<TagElsSink, Kafka.Sink.Serialization.Avro.EntityKey, Post.Infrastructure.Sinks.Avro.TagSearch>();
    builder.Services.AddKafkaSinkServices<ShortLinkElsSink, Kafka.Sink.Serialization.Avro.EntityKey, Post.Infrastructure.Sinks.Avro.ShortLinkSearch>();
}

var app = builder.Build();
app.MapAppObservability(enableGrpcHealthChecks: true);
app.MapGrpcService<CategoryGrpcServiceImpl>();
app.MapGrpcService<SeriesGrpcServiceImpl>();
app.MapGrpcService<TagGrpcServiceImpl>();
app.MapGrpcService<PostGrpcServiceImpl>();
app.MapGrpcService<PostExportGrpcServiceImpl>();
app.MapGrpcService<CommentExportGrpcServiceImpl>();
app.MapGrpcService<CategoryExportGrpcServiceImpl>();
app.MapGrpcService<SeriesExportGrpcServiceImpl>();
app.MapGrpcService<TagExportGrpcServiceImpl>();
app.MapGrpcService<ShortLinkGrpcServiceImpl>();
app.MapGrpcService<ShortLinkExportGrpcServiceImpl>();
app.MapGrpcService<PostImportGrpcServiceImpl>();
app.MapGet("/health", () => Results.Ok(ServiceResult.Success(new { status = "healthy", service = "post" })));

app.Run();
