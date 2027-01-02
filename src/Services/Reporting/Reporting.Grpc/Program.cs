using Contracts.Common;
using Contracts.Results;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Microsoft.EntityFrameworkCore;
using Observability;
using Reporting.Application;
using Reporting.Grpc.Services;
using Reporting.Infrastructure;
using Reporting.Infrastructure.Persistence;
using Auth.Infrastructure.Sinks.Avro;
using Post.Infrastructure.Sinks.Avro;
using Notification.Infrastructure.Sinks.Avro;
using Jobs.Infrastructure.Sinks.Avro;
using Media.Infrastructure.Sinks.Avro;
using Reporting.Infrastructure.Projections.Auth;
using Reporting.Infrastructure.Projections.Jobs;
using Reporting.Infrastructure.Projections.Media;
using Reporting.Infrastructure.Projections.Notification;
using Reporting.Infrastructure.Projections.Post;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability("app-reporting", enableGrpcHealthChecks: true);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddGrpc(options => options.Interceptors.Add<JwtValidationInterceptor>());
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

if (builder.Configuration.GetValue<bool>("Worker"))
{
    builder.Services.AddKafkaSinkServices<AuthUserProjectionSink, EntityKey, UserSearch>();
    builder.Services.AddKafkaSinkServices<AuthRoleProjectionSink, EntityKey, Role>();
    builder.Services.AddKafkaSinkServices<PostProjectionConsumer, EntityKey, PostSearch>();
    builder.Services.AddKafkaSinkServices<CommentProjectionConsumer, EntityKey, CommentSearch>();
    builder.Services.AddKafkaSinkServices<PostViewProjectionConsumer, EntityKey, PostViewSearch>();
    builder.Services.AddKafkaSinkServices<CategoryProjectionConsumer, EntityKey, CategorySearch>();
    builder.Services.AddKafkaSinkServices<TagProjectionConsumer, EntityKey, TagSearch>();
    builder.Services.AddKafkaSinkServices<ShortLinkClickProjectionConsumer, EntityKey, ShortLinkClick>();
    builder.Services.AddKafkaSinkServices<ShortLinkProjectionConsumer, EntityKey, ShortLinkSearch>();
    builder.Services.AddKafkaSinkServices<SeriesProjectionConsumer, EntityKey, SeriesSearch>();
    builder.Services.AddKafkaSinkServices<NewsletterSubscriptionProjectionConsumer, EntityKey, NewsletterSubscription>();
    builder.Services.AddKafkaSinkServices<TelegramSubscriptionProjectionConsumer, EntityKey, TelegramSubscription>();
    builder.Services.AddKafkaSinkServices<BroadcastJobProjectionConsumer, EntityKey, BroadcastJob>();
    builder.Services.AddKafkaSinkServices<MediaFileProjectionConsumer, EntityKey, MediaFileSearch>();
}

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ReportingDbContext>();
    await dbContext.Database.MigrateAsync();
}

app.MapAppObservability(enableGrpcHealthChecks: true);
app.MapGrpcService<ReportingGrpcServiceImpl>();
app.MapGet("/health", () => Results.Ok(ServiceResult.Success(new { status = "healthy", service = "reporting" })));
app.Run();

public partial class Program { }
