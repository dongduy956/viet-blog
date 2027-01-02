using System.Security.Claims;
using Contracts.Results;
using Contracts.Common;
using Contracts.Configurations;
using Jobs.Application;
using Jobs.Grpc.Services;
using Jobs.Infrastructure;
using Jobs.Infrastructure.Sinks;
using Jobs.Infrastructure.Sinks.Avro;
using Kafka.Sink;
using Kafka.Sink.Serialization.Avro;
using Observability;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability("app-jobs", enableGrpcHealthChecks: true);

builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddGrpc(options => options.Interceptors.Add<AuditInterceptor>());
builder.Services.AddRemoteAuditTrail(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<GrpcOptions>(builder.Configuration.GetSection(GrpcOptions.SectionName));
builder.Services.AddScoped<IExportRelationResolver, ExportRelationResolver>();
builder.Services.AddSingleton<ExportSocketTokenValidator>();
if (builder.Configuration.GetValue<bool>("Worker"))
{
    builder.Services.AddDbSinkServices<BroadcastJobKafka>();
    builder.Services.AddKafkaSinkServices<BroadcastJobElsSink, EntityKey, BroadcastJob>();
}

var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new();
var rsa = RsaKeyHelper.CreateFromPublicKey(jwt.PublicKey);
builder.Services.AddSingleton(rsa);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new RsaSecurityKey(rsa),
        ValidateIssuer = true,
        ValidIssuer = jwt.Issuer,
        ValidateAudience = true,
        ValidAudience = jwt.Audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});
builder.Services.AddAuthorizationBuilder().AddPolicy(JobGrpcServiceImpl.ExportPolicy, policy =>
    policy.RequireAuthenticatedUser().RequireAssertion(context =>
        long.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) && userId > 0));
builder.Services.AddCors(cors => cors.AddPolicy("Imports", policy =>
{
    var origins = builder.Configuration.GetSection("Jobs:ImportAllowedOrigins").Get<string[]>()
        ?? ["http://localhost:3000"];
    policy.WithOrigins(origins)
        .AllowAnyHeader()
        .WithMethods("GET", "POST", "PUT")
        .WithExposedHeaders("Content-Disposition", "Content-Length");
}));

var app = builder.Build();
app.MapAppObservability(enableGrpcHealthChecks: true);

app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
app.UseCors("Imports");
app.UseAuthentication();
app.UseAuthorization();
app.MapGrpcService<JobGrpcServiceImpl>().RequireAuthorization(JobGrpcServiceImpl.ExportPolicy);
app.MapGrpcService<BroadcastExportGrpcServiceImpl>();
app.MapExportNotifications();
app.MapBroadcastNotifications();
app.MapImportEndpoints();
app.MapImportNotifications();
app.MapGet("/health", () => Results.Ok(ServiceResult.Success(new { status = "healthy", service = "jobs" })));
await app.RunAsync();

public partial class Program;
